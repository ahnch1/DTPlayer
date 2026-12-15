using System.Text.Json;
using System.Text.Json.Serialization;

namespace DTPlayer.Converter;

/// <summary>exporter.js 가 내놓는 JSON (three.js 좌표 그대로, mm). 이름은 스크립트의 짧은 키와 같음</summary>
public sealed class RawExport
{
    public string? Error { get; set; }
    public string Title { get; set; } = "";
    public RawEdition? Edition { get; set; }
    public List<RawTab> Tabs { get; set; } = new();
    public List<RawNode> Nodes { get; set; } = new();
    public List<RawGeometry> Geometries { get; set; } = new();
    public List<RawMaterial> Materials { get; set; } = new();
    public List<RawTexture> Textures { get; set; } = new();
    public List<string> Warnings { get; set; } = new();

    static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, NumberHandling = JsonNumberHandling.AllowReadingFromString };

    public static RawExport Parse(string json) =>
        JsonSerializer.Deserialize<RawExport>(json, Options) ?? throw new InvalidDataException("내보내기 결과가 비었음");
}

public sealed class RawEdition
{
    public string? Ed { get; set; }
    public string? Text { get; set; }
}

public sealed class RawTab
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsSub { get; set; }
    public string? Background { get; set; }
    public Dictionary<string, double[][]> Views { get; set; } = new();
    public List<RawLabel> Labels { get; set; } = new();
    public List<RawStep> Steps { get; set; } = new();
    public int Root { get; set; }
    public RawAnim? Anim { get; set; }
}

public sealed class RawLabel
{
    public double[] P { get; set; } = Array.Empty<double>();
    public string T { get; set; } = "";
    public string? T2 { get; set; }
    public string? C { get; set; }
    public string? K { get; set; }
    public bool Ess { get; set; }
    public string? Grp { get; set; }
}

public sealed class RawStep
{
    public string No { get; set; } = "";
    public string Name { get; set; } = "";
    public string What { get; set; } = "";
    public string Where { get; set; } = "";
    public double Dur { get; set; }
}

public sealed class RawNode
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public double[]? P { get; set; }
    public double[]? Q { get; set; }
    public double[]? S { get; set; }
    public bool Hidden { get; set; }
    public int Ro { get; set; }
    public bool Strip { get; set; }
    public int Geo { get; set; } = -1;
    public int[]? Mat { get; set; }
    public RawLight? Light { get; set; }
    public RawInfo? Info { get; set; }
    public string? Cut { get; set; }
    public string? Fill { get; set; }
    public int[]? Kids { get; set; }
}

public sealed class RawLight
{
    public string Kind { get; set; } = "";
    public string Color { get; set; } = "#ffffff";
    public double Intensity { get; set; }
    public string? Ground { get; set; }
}

public sealed class RawInfo
{
    public string Name { get; set; } = "";
    public string Src { get; set; } = "";
    public string Note { get; set; } = "";
}

public sealed class RawGeometry
{
    public string Type { get; set; } = "";
    public string Topo { get; set; } = "tri";
    public double[] Pos { get; set; } = Array.Empty<double>();
    public double[]? Nrm { get; set; }
    public double[]? Uv { get; set; }
    public double[]? Col { get; set; }
    public int[]? Idx { get; set; }
    /// <summary>[start, count, materialIndex]</summary>
    public int[][]? Groups { get; set; }
}

public sealed class RawMaterial
{
    public string Type { get; set; } = "";
    public string? Color { get; set; }
    public double Opacity { get; set; } = 1;
    public bool Transparent { get; set; }
    public int Side { get; set; }
    public bool DepthWrite { get; set; } = true;
    public double AlphaTest { get; set; }
    public bool VertexColors { get; set; }
    public bool Visible { get; set; } = true;
    public double? Metal { get; set; }
    public double? Rough { get; set; }
    public string? Emissive { get; set; }
    public double? Ei { get; set; }
    public int Map { get; set; } = -1;
}

public sealed class RawTexture
{
    public string Png { get; set; } = "";
    public int W { get; set; }
    public int H { get; set; }
    public bool FlipY { get; set; } = true;
}

/// <summary>공정 표본 (exporter.js animate)</summary>
public sealed class RawAnim
{
    public double Rate { get; set; }
    public int Samples { get; set; }
    public List<RawClip> Clips { get; set; } = new();
}

public sealed class RawClip
{
    public double Dur { get; set; }
    public List<RawFrame> Frames { get; set; } = new();
}

/// <summary>표본 하나: 시각(초) + 바뀐 노드들 [노드, px, py, pz, qx, qy, qz, qw, sx, sy, sz, 보임, [재질…] 또는 null]</summary>
public sealed class RawFrame
{
    public double T { get; set; }
    public List<JsonElement[]> C { get; set; } = new();
}
