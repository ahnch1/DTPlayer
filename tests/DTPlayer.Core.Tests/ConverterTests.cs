using DTPlayer.Converter;
using DTPlayer.Core.Scene;

namespace DTPlayer.Core.Tests;

public class ConverterTests
{
    const string Html = """
        <html><head><title>트윈 &amp; 테스트</title></head><body>
        <script>/** Copyright 2010-2021 Three.js Authors */ var THREE={};</script>
        <script>window.__SPECS__=[];</script>
        <script>(function () {
          const TABS = [];
          let cam, renderer, controls, active = 0;
        })();</script></body></html>
        """;

    [Fact]
    public void Harness_InsertsSceneHook_AfterThree_AndExposesTabs()
    {
        var h = TwinHtml.Build(Html);
        Assert.True(h.SceneHooked);
        Assert.True(h.TabsHooked);
        var hook = h.Html.IndexOf("__DT_SCENES__", StringComparison.Ordinal);
        Assert.True(hook > h.Html.IndexOf("Three.js Authors", StringComparison.Ordinal));
        Assert.True(hook < h.Html.IndexOf("__SPECS__", StringComparison.Ordinal));
        Assert.Contains("G.__DT__ = { TABS:", h.Html);
        Assert.True(h.Html.IndexOf("G.__DT__", StringComparison.Ordinal) < h.Html.IndexOf("let cam, renderer", StringComparison.Ordinal));
        Assert.Equal("트윈 & 테스트", TwinHtml.Title(Html));
    }

    [Fact]
    public void Harness_WithoutTabs_StillHooksScenes()
    {
        var h = TwinHtml.Build("<script>/* Three.js Authors */</script><script>x()</script>");
        Assert.True(h.SceneHooked);
        Assert.False(h.TabsHooked);
    }

    static RawExport Sample() => RawExport.Parse("""
        {
          "title": "T", "edition": { "text": "공유용" },
          "tabs": [ { "key": "u1", "name": "Unit 1", "background": "#f5f7fa", "root": 0,
                      "views": { "iso": [[-2600, 2900, 3800], [0, 1150, 0]] },
                      "labels": [ { "p": [100, -759, 2000], "t": "프레임", "t2": "FRAME", "c": "red", "k": "size", "ess": true } ],
                      "steps": [ { "no": "1", "name": "준비", "what": "w", "where": "d", "dur": 9.5 } ] } ],
          "nodes": [
            { "name": "scene", "type": "Scene", "kids": [1, 2, 3, 4] },
            { "name": "box", "type": "Mesh", "p": [1000, 0, 500], "q": [0, 0.7071068, 0, 0.7071068], "geo": 0, "mat": [0], "info": { "name": "상자", "src": "s", "note": "" } },
            { "name": "grid", "type": "GridHelper", "geo": 1, "mat": [1] },
            { "name": "sun", "type": "DirectionalLight", "light": { "kind": "DirectionalLight", "color": "#ffffff", "intensity": 0.7 } },
            { "name": "hidden", "type": "Mesh", "hidden": true, "geo": 0, "mat": [0], "cut": "inc" }
          ],
          "geometries": [
            { "type": "BufferGeometry", "topo": "tri", "pos": [0,0,0, 1000,0,0, 0,1000,0], "nrm": [0,0,1, 0,0,1, 0,0,1], "uv": [0,0, 1,0, 0,1] },
            { "type": "BufferGeometry", "topo": "lines", "pos": [0,0,0, 1000,0,0, 0,0,0, 0,0,1000], "col": [1,0,0, 1,0,0, 0,0,1, 0,0,1] }
          ],
          "materials": [
            { "type": "MeshStandardMaterial", "color": "#ff8800", "opacity": 0.5, "transparent": true, "side": 2, "metal": 0.1, "rough": 0.6 },
            { "type": "LineBasicMaterial", "color": "#ffffff", "opacity": 1, "vertexColors": true }
          ],
          "textures": [ { "png": "data:image/png;base64,QUJD", "w": 2, "h": 1 } ]
        }
        """);

    [Fact]
    public void Convert_TransformsNodes_Geometry_AndMaterials()
    {
        var s = SceneConverter.Convert(Sample());
        Assert.Equal("공유용", s.Edition);
        var box = s.Nodes[1];
        Assert.Equal(DtNodeKind.Mesh, box.Kind);
        Assert.Equal(new[] { 1f, 0f, -0.5f }, box.Position);
        Assert.Equal(-0.7071068f, box.Rotation![1], 5);
        Assert.Equal("상자", box.Info!.Name);
        var mesh = s.Meshes[box.Mesh];
        Assert.Equal(new[] { 0, 2, 1 }, mesh.Submeshes[0]);                    // 감김 방향 뒤집힘
        Assert.Equal(new[] { 0f, 0f, -1f }, mesh.Normals![..3]);               // 법선 z 뒤집힘
        Assert.Equal(1f, mesh.Vertices[3]);                                    // mm → m
        var m = s.Materials[box.Materials![0]];
        Assert.Equal(("#FF8800", DtShading.Lit, true, true), (m.Color, m.Shading, m.Transparent, m.DoubleSided));
        Assert.Equal(0.4f, m.Smoothness, 4);
        Assert.Equal("QUJD", s.Textures[0].Png);                               // data URL 머리 뗌
        Assert.Equal(DtNodeKind.Light, s.Nodes[3].Kind);
        Assert.True(s.Nodes[4].Hidden);
        Assert.Equal("inc", s.Nodes[4].Cut);
        Assert.Equal(box.Mesh, s.Nodes[4].Mesh);                               // 같은 형상은 한 번
    }

    [Fact]
    public void Convert_SplitsVertexColoredLines_PerColor()
    {
        var s = SceneConverter.Convert(Sample());
        var grid = s.Nodes[2];
        Assert.Equal(DtNodeKind.Lines, grid.Kind);
        var mesh = s.Meshes[grid.Mesh];
        Assert.Equal(DtTopology.Lines, mesh.Topology);
        Assert.Equal(2, mesh.Submeshes.Count);
        Assert.Equal(new[] { "#FF0000", "#0000FF" }, grid.Materials!.Select(i => s.Materials[i].Color));
        Assert.All(grid.Materials!, i => Assert.Equal(DtShading.Unlit, s.Materials[i].Shading));
    }

    [Fact]
    public void Convert_Tab_ViewsLabelsSteps()
    {
        var t = SceneConverter.Convert(Sample()).Tabs[0];
        Assert.Equal("#F5F7FA", t.Background);
        Assert.Equal(new[] { -2.6f, 2.9f, -3.8f }, t.Views["iso"].Position);
        Assert.Equal(new[] { 0.1f, 2f, -0.759f }, t.Labels[0].Position);
        Assert.Equal(("FRAME", "size", true), (t.Labels[0].Code, t.Labels[0].Kind, t.Labels[0].Essential));
        Assert.Equal(9.5f, t.Steps[0].Duration);
    }

    [Fact]
    public void Json_RoundTrip_KeepsEverything()
    {
        var s = SceneConverter.Convert(Sample());
        var back = DtSceneJson.Read(DtSceneJson.Write(s));
        Assert.Equal(DtSceneJson.Write(s), DtSceneJson.Write(back));
        Assert.Equal(SceneStats.Of(s), SceneStats.Of(back));
        Assert.Equal(5, SceneStats.CountReachable(back, back.Tabs[0].Root));
    }

    [Fact]
    public void Json_RejectsOtherFormats()
    {
        Assert.Throws<InvalidDataException>(() => DtSceneJson.Read("""{ "format": "something", "version": 1 }"""));
        Assert.Throws<InvalidDataException>(() => DtSceneJson.Read("""{ "format": "dtplayer-scene", "version": 99 }"""));
    }

    [Fact]
    public void ExporterError_IsReported()
    {
        var e = Assert.Throws<InvalidOperationException>(() => SceneConverter.Convert(RawExport.Parse("""{ "error": "boom" }""")));
        Assert.Contains("boom", e.Message);
    }
}
