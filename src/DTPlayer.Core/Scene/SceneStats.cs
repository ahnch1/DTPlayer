namespace DTPlayer.Core.Scene;

/// <summary>씬 요약 (변환기 출력 · 앱 시작 로그 · 검사용)</summary>
public readonly record struct SceneStats(int Tabs, int Nodes, int Renderables, int Meshes, int Materials, int Textures, long Vertices, long Triangles)
{
    public static SceneStats Of(DtScene s)
    {
        long verts = 0, tris = 0;
        foreach (var m in s.Meshes)
        {
            verts += m.VertexCount;
            if (m.Topology == DtTopology.Triangles) foreach (var sm in m.Submeshes) tris += sm.Length / 3;
        }
        return new SceneStats(s.Tabs.Count, s.Nodes.Count, s.Nodes.Count(n => n.IsRenderable), s.Meshes.Count, s.Materials.Count, s.Textures.Count, verts, tris);
    }

    /// <summary>탭의 뿌리에서 닿는 노드 수 (자식 번호가 틀리면 예외)</summary>
    public static int CountReachable(DtScene s, int root)
    {
        var seen = new HashSet<int>();
        var stack = new Stack<int>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var i = stack.Pop();
            if (i < 0 || i >= s.Nodes.Count) throw new InvalidDataException($"노드 번호 범위 밖: {i}");
            if (!seen.Add(i)) throw new InvalidDataException($"노드가 두 번 쓰임: {i}");
            if (s.Nodes[i].Children is { } kids) foreach (var k in kids) stack.Push(k);
        }
        return seen.Count;
    }

    public override string ToString() =>
        $"탭 {Tabs} · 노드 {Nodes:N0} (그리는 것 {Renderables:N0}) · 형상 {Meshes:N0} · 재질 {Materials:N0} · 텍스처 {Textures:N0} · 정점 {Vertices:N0} · 삼각형 {Triangles:N0}";
}
