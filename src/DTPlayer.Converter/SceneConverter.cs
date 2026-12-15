using DTPlayer.Core.Scene;

namespace DTPlayer.Converter;

/// <summary>
/// exporter.js 결과(three.js 좌표, mm) → DtScene (Unity 좌표, m).
///   노드 번호 · 텍스처 번호는 그대로. 형상은 (형상, 정점 색 사용) 별로 만들고, 정점 색 선(GridHelper)은 색마다 서브메시 + 단색 재질로 나눔
///   (Unity 기본 셰이더는 정점 색을 안 씀).
/// </summary>
public sealed class SceneConverter
{
    readonly RawExport raw;
    readonly DtScene scene = new();
    readonly Dictionary<int, int> meshOf = new();                       // 원본 형상 → 메시
    readonly Dictionary<(int Geo, int Mat), (int Mesh, int[] Mats)> colorSplit = new();
    readonly Dictionary<(int Mat, string Color), int> tinted = new();   // 정점 색 재질 + 색 → 단색 재질

    SceneConverter(RawExport raw) => this.raw = raw;

    public static DtScene Convert(RawExport raw)
    {
        if (raw.Error != null) throw new InvalidOperationException("페이지에서 내보내기 실패: " + raw.Error);
        return new SceneConverter(raw).Run();
    }

    DtScene Run()
    {
        scene.Title = raw.Title;
        scene.Edition = raw.Edition?.Text ?? "";
        scene.Warnings.AddRange(raw.Warnings);
        foreach (var t in raw.Textures) scene.Textures.Add(Texture(t));
        foreach (var m in raw.Materials) scene.Materials.Add(Material(m));
        foreach (var n in raw.Nodes) scene.Nodes.Add(Node(n));
        foreach (var t in raw.Tabs) scene.Tabs.Add(Tab(t));
        return scene;
    }

    static DtTexture Texture(RawTexture t)
    {
        var comma = t.Png.IndexOf(',');
        return new DtTexture { Width = t.W, Height = t.H, Png = comma >= 0 ? t.Png.Substring(comma + 1) : t.Png };
    }

    static DtMaterial Material(RawMaterial m)
    {
        var unlit = m.Type is "MeshBasicMaterial" or "LineBasicMaterial" or "LineDashedMaterial" or "SpriteMaterial" or "PointsMaterial";
        return new DtMaterial
        {
            Origin = m.Type,
            Shading = unlit ? DtShading.Unlit : DtShading.Lit,
            Color = Hex(m.Color ?? "#ffffff"),
            Opacity = (float)Math.Clamp(m.Opacity, 0, 1),
            Transparent = m.Transparent,
            DoubleSided = m.Side != 0,                     // three: 0 앞면 · 1 뒷면 · 2 양면 (뒷면만은 양면으로)
            Metallic = (float)(m.Metal ?? 0),
            Smoothness = (float)(1 - (m.Rough ?? 0.65)),
            Emission = m.Emissive != null ? Hex(m.Emissive) : null,
            EmissionIntensity = (float)(m.Ei ?? 0),
            Texture = m.Map,
            AlphaCutoff = (float)m.AlphaTest,
            DepthWrite = m.DepthWrite,
        };
    }

    static string Hex(string c) => c.StartsWith("#", StringComparison.Ordinal) ? c.ToUpperInvariant() : "#" + c.ToUpperInvariant();

    DtNode Node(RawNode n)
    {
        var d = new DtNode
        {
            Name = n.Name,
            Hidden = n.Hidden,
            RenderOrder = n.Ro,
            Cut = n.Cut,
            Fill = n.Fill,
            Children = n.Kids,
        };
        if (n.P is { Length: 3 } p) d.Position = ThreeAxes.Position(p[0], p[1], p[2]);
        if (n.Q is { Length: 4 } q) d.Rotation = ThreeAxes.Rotation(q[0], q[1], q[2], q[3]);
        if (n.S is { Length: 3 } s) d.Scale = new[] { (float)s[0], (float)s[1], (float)s[2] };
        if (n.Info is { } i) d.Info = new DtInfo { Name = i.Name, Source = i.Src, Note = i.Note };
        if (n.Light is { } l)
        {
            d.Kind = DtNodeKind.Light;
            d.Light = new DtLight { Type = l.Kind, Color = Hex(l.Color), Ground = l.Ground != null ? Hex(l.Ground) : null, Intensity = (float)l.Intensity };
        }
        else if (n.Geo >= 0 && n.Geo < raw.Geometries.Count && n.Mat is { Length: > 0 } mats)
        {
            var g = raw.Geometries[n.Geo];
            d.Kind = g.Topo == "lines" ? DtNodeKind.Lines : DtNodeKind.Mesh;
            var first = mats[0];
            if (first >= 0 && raw.Materials[first].VertexColors && g.Col != null)
                (d.Mesh, d.Materials) = ColorSplitMesh(n.Geo, first, n.Strip);
            else
            {
                d.Mesh = Mesh(n.Geo, n.Strip);
                d.Materials = SubmeshMaterials(g, mats);
            }
            if (mats.All(m => m >= 0 && !raw.Materials[m].Visible)) d.Hidden = true;
        }
        return d;
    }

    /// <summary>공정 중 바뀐 재질 배열 → 서브메시별 재질 (정점 색으로 나눈 노드는 재질 채널 없음)</summary>
    int[]? AnimatedMaterials(int node, int[] mats)
    {
        var n = raw.Nodes[node];
        if (n.Geo < 0 || n.Geo >= raw.Geometries.Count || mats.Length == 0) return null;
        if (mats[0] >= 0 && mats[0] < raw.Materials.Count && raw.Materials[mats[0]].VertexColors) return null;
        return SubmeshMaterials(raw.Geometries[n.Geo], mats);
    }

    /// <summary>서브메시(그룹)별 재질 번호: 그룹의 materialIndex 로 노드 재질 배열에서 고름</summary>
    static int[] SubmeshMaterials(RawGeometry g, int[] mats)
    {
        if (g.Groups is not { Length: > 1 } groups || g.Topo == "lines") return new[] { mats[0] };
        return groups.Select(x => mats[Math.Min(x.Length > 2 ? x[2] : 0, mats.Length - 1)]).ToArray();
    }

    int Mesh(int geo, bool strip)
    {
        var key = strip ? ~geo : geo;
        if (meshOf.TryGetValue(key, out var id)) return id;
        var g = raw.Geometries[geo];
        var m = BaseMesh(g);
        var indices = Indices(g);
        if (g.Topo == "lines")
        {
            m.Submeshes.Add(strip ? StripToSegments(indices) : indices);
        }
        else if (g.Groups is { Length: > 1 } groups)
        {
            foreach (var gr in groups)
            {
                var start = Math.Max(0, gr[0]);
                var count = Math.Min(gr[1], indices.Length - start);
                var part = new int[Math.Max(0, count)];
                Array.Copy(indices, start, part, 0, part.Length);
                ThreeAxes.FlipWinding(part);
                m.Submeshes.Add(part);
            }
        }
        else
        {
            ThreeAxes.FlipWinding(indices);
            m.Submeshes.Add(indices);
        }
        id = scene.Meshes.Count;
        scene.Meshes.Add(m);
        meshOf[key] = id;
        return id;
    }

    static DtMesh BaseMesh(RawGeometry g) => new()
    {
        Topology = g.Topo == "lines" ? DtTopology.Lines : DtTopology.Triangles,
        Vertices = ThreeAxes.Points(g.Pos, ThreeAxes.MillimetersToMeters),
        Normals = g.Topo == "lines" || g.Nrm == null ? null : ThreeAxes.Points(g.Nrm, 1f),
        Uvs = g.Topo == "lines" || g.Uv == null ? null : g.Uv.Select(v => (float)v).ToArray(),
    };

    static int[] Indices(RawGeometry g) => g.Idx is { } idx ? (int[])idx.Clone() : Enumerable.Range(0, g.Pos.Length / 3).ToArray();

    static int[] StripToSegments(int[] strip)
    {
        if (strip.Length < 2) return Array.Empty<int>();
        var r = new int[(strip.Length - 1) * 2];
        for (var i = 0; i + 1 < strip.Length; i++) { r[i * 2] = strip[i]; r[i * 2 + 1] = strip[i + 1]; }
        return r;
    }

    /// <summary>정점 색 형상: 선분(또는 삼각형)의 첫 정점 색으로 묶어 색마다 서브메시 · 단색 재질</summary>
    (int Mesh, int[] Mats) ColorSplitMesh(int geo, int mat, bool strip)
    {
        if (colorSplit.TryGetValue((geo, mat), out var done)) return done;
        var g = raw.Geometries[geo];
        var m = BaseMesh(g);
        var lines = g.Topo == "lines";
        var indices = Indices(g);
        if (lines && strip) indices = StripToSegments(indices);
        var per = lines ? 2 : 3;
        var byColor = new Dictionary<string, List<int>>();
        var order = new List<string>();
        for (var i = 0; i + per - 1 < indices.Length; i += per)
        {
            var c = ColorAt(g.Col!, indices[i]);
            if (!byColor.TryGetValue(c, out var list)) { byColor[c] = list = new List<int>(); order.Add(c); }
            for (var k = 0; k < per; k++) list.Add(indices[i + k]);
        }
        var mats = new int[order.Count];
        for (var j = 0; j < order.Count; j++)
        {
            var part = byColor[order[j]].ToArray();
            if (!lines) ThreeAxes.FlipWinding(part);
            m.Submeshes.Add(part);
            mats[j] = Tinted(mat, order[j]);
        }
        var id = scene.Meshes.Count;
        scene.Meshes.Add(m);
        return colorSplit[(geo, mat)] = (id, mats);
    }

    static string ColorAt(double[] col, int v)
    {
        int C(int k) => (int)Math.Round(Math.Clamp(col[v * 3 + k], 0, 1) * 255);
        return $"#{C(0):X2}{C(1):X2}{C(2):X2}";
    }

    int Tinted(int mat, string color)
    {
        if (tinted.TryGetValue((mat, color), out var id)) return id;
        var src = scene.Materials[mat];
        var baseColor = src.Color.Equals("#FFFFFF", StringComparison.OrdinalIgnoreCase) ? color : Multiply(src.Color, color);
        var copy = new DtMaterial
        {
            Origin = src.Origin, Shading = src.Shading, Color = baseColor, Opacity = src.Opacity, Transparent = src.Transparent,
            DoubleSided = src.DoubleSided, Metallic = src.Metallic, Smoothness = src.Smoothness, Texture = src.Texture,
            AlphaCutoff = src.AlphaCutoff, DepthWrite = src.DepthWrite, Emission = src.Emission, EmissionIntensity = src.EmissionIntensity,
        };
        id = scene.Materials.Count;
        scene.Materials.Add(copy);
        return tinted[(mat, color)] = id;
    }

    static string Multiply(string a, string b)
    {
        int P(string s, int k) => System.Convert.ToInt32(s.Substring(1 + k * 2, 2), 16);
        return $"#{P(a, 0) * P(b, 0) / 255:X2}{P(a, 1) * P(b, 1) / 255:X2}{P(a, 2) * P(b, 2) / 255:X2}";
    }

    DtTab Tab(RawTab t)
    {
        var tab = new DtTab { Key = t.Key, Name = t.Name, IsSub = t.IsSub, Background = t.Background != null ? Hex(t.Background) : null, Root = t.Root };
        foreach (var (k, v) in t.Views)
        {
            if (v.Length < 2 || v[0].Length < 3 || v[1].Length < 3) continue;
            tab.Views[k] = new DtView
            {
                Position = ThreeAxes.Position(v[0][0], v[0][1], v[0][2]),
                Target = ThreeAxes.Position(v[1][0], v[1][1], v[1][2]),
            };
        }
        foreach (var l in t.Labels)
        {
            if (l.P.Length < 3) continue;
            tab.Labels.Add(new DtLabel
            {
                Position = ThreeAxes.FromTwinWorld(l.P[0], l.P[1], l.P[2]),
                Text = l.T, Code = l.T2, Style = l.C, Kind = l.K, Essential = l.Ess, Group = l.Grp,
            });
        }
        if (t.Anim != null) tab.Clips = AnimationBuilder.Build(t.Anim, raw.Nodes, AnimatedMaterials);
        foreach (var s in t.Steps)
            tab.Steps.Add(new DtStep { No = s.No, Name = s.Name, What = s.What, Where = s.Where, Duration = (float)s.Dur });
        return tab;
    }
}
