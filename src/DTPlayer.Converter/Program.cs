using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using DTPlayer.Converter;
using DTPlayer.Core;
using DTPlayer.Core.Scene;

// dtconvert — HTML 트윈 → .dtscene.json
//   convert <입력.html> [-o 출력.dtscene.json] [--browser 경로] [--timeout 초] [--raw 원본내보내기.json] [--harness 하네스.html]
//       출력 기본: unity/Assets/StreamingAssets/Scenes/<입력 이름>.dtscene.json (저장소 루트를 찾으면), 아니면 입력 옆
//   info <씬.dtscene.json>  — 요약 (탭 · 노드 · 형상 수)
Console.OutputEncoding = Encoding.UTF8;
try
{
    return args.Length switch
    {
        > 1 when args[0] == "convert" => await Convert(args.Skip(1).ToArray()),
        2 when args[0] == "info" => Info(args[1]),
        _ => Usage(),
    };
}
catch (Exception e)
{
    Console.Error.WriteLine($"실패: {e.Message}");
    return 1;
}

static int Usage()
{
    Console.WriteLine($"""
        dtconvert ({AppInfo.Title}) — HTML 트윈 → DTPlayer 씬
          dtconvert convert <입력.html> [-o 출력{DtSceneJson.Extension}] [--browser msedge.exe] [--timeout 초] [--raw 원본.json] [--harness 하네스.html]
          dtconvert info <씬{DtSceneJson.Extension}>
        """);
    return 2;
}

static async Task<int> Convert(string[] a)
{
    string input = a[0], output = "", browser = "";
    string? rawPath = null, harnessPath = null;
    var timeout = TimeSpan.FromSeconds(300);
    var rate = 15.0;
    for (var i = 1; i < a.Length; i++)
    {
        string Next() => i + 1 < a.Length ? a[++i] : throw new ArgumentException($"{a[i]} 뒤에 값이 없음");
        switch (a[i])
        {
            case "-o": output = Next(); break;
            case "--browser": browser = Next(); break;
            case "--timeout": timeout = TimeSpan.FromSeconds(double.Parse(Next())); break;
            case "--raw": rawPath = Next(); break;
            case "--rate": rate = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
            case "--harness": harnessPath = Next(); break;
            default: throw new ArgumentException($"모르는 옵션: {a[i]}");
        }
    }
    input = Path.GetFullPath(input);
    if (!File.Exists(input)) throw new FileNotFoundException("입력 HTML 없음", input);
    if (output.Length == 0) output = DefaultOutput(input);
    var sw = Stopwatch.StartNew();

    var html = await File.ReadAllTextAsync(input, Encoding.UTF8);
    var harness = TwinHtml.Build(html);
    Console.WriteLine($"입력: {input} ({new FileInfo(input).Length:N0} B) · 탭 훅 {(harness.TabsHooked ? "있음" : "없음 (씬 전부 내보냄)")} · 씬 훅 {(harness.SceneHooked ? "있음" : "없음")}");

    var exe = HeadlessBrowser.Find(browser) ?? throw new FileNotFoundException("Edge/Chrome 을 찾지 못함 (--browser 로 지정)");
    var tmpHtml = harnessPath != null ? Path.GetFullPath(harnessPath) : Path.Combine(Path.GetTempPath(), $"dtplayer-harness-{Guid.NewGuid():N}.html");
    await File.WriteAllTextAsync(tmpHtml, harness.Html, new UTF8Encoding(false));
    string json;
    try
    {
        Console.WriteLine($"브라우저: {exe}");
        await using var b = await HeadlessBrowser.LaunchAsync(exe, timeout);
        await b.NavigateAsync(new Uri(tmpHtml).AbsoluteUri, timeout);
        await b.WaitUntilAsync("document.readyState === 'complete' && (window.__DT__ || (window.__DT_SCENES__ && window.__DT_SCENES__.length))", timeout);
        await b.EvaluateAsync(TwinHtml.Resource("exporter.js"), timeout);
        json = (await b.EvaluateAsync($"window.__dtExport({{ rate: {rate.ToString(System.Globalization.CultureInfo.InvariantCulture)} }})", timeout))?.ToString() ?? throw new InvalidOperationException("내보내기 결과 없음");
        Console.WriteLine($"내보내기: {json.Length:N0} 자 ({sw.Elapsed.TotalSeconds:F1}초)");
    }
    finally
    {
        if (harnessPath == null) File.Delete(tmpHtml);
    }
    if (rawPath != null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(rawPath))!);
        await File.WriteAllTextAsync(rawPath, json, new UTF8Encoding(false));
    }

    var scene = SceneConverter.Convert(RawExport.Parse(json));
    if (scene.Title.Length == 0) scene.Title = TwinHtml.Title(html);
    scene.Source = new DtSource
    {
        File = Path.GetFileName(input),
        Bytes = new FileInfo(input).Length,
        Sha256 = System.Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(html))).ToLowerInvariant(),
        ConvertedAt = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"),
        Converter = $"dtconvert {AppInfo.Version}",
    };
    foreach (var t in scene.Tabs) SceneStats.CountReachable(scene, t.Root);   // 노드 번호 검사

    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
    await using (var w = new StreamWriter(output, false, new UTF8Encoding(false))) DtSceneJson.Write(scene, w);
    Report(scene, output);
    Console.WriteLine($"완료 ({sw.Elapsed.TotalSeconds:F1}초)");
    return 0;
}

static int Info(string path)
{
    var scene = DtSceneJson.Read(File.ReadAllText(path, Encoding.UTF8));
    Report(scene, path);
    return 0;
}

static void Report(DtScene scene, string path)
{
    Console.WriteLine($"씬: {path} ({new FileInfo(path).Length:N0} B)");
    Console.WriteLine($"  {scene.Title}{(scene.Edition.Length > 0 ? " · " + scene.Edition : "")}");
    Console.WriteLine($"  {SceneStats.Of(scene)}");
    foreach (var t in scene.Tabs)
        Console.WriteLine($"  [{t.Key}] {t.Name}: 노드 {SceneStats.CountReachable(scene, t.Root):N0} · 시점 {t.Views.Count} · 라벨 {t.Labels.Count} · 공정 {t.Steps.Count} · 움직이는 노드 {t.Clips.FirstOrDefault()?.Tracks.Count ?? 0} · 키 {t.Clips.Sum(c => c.Tracks.Sum(k => (k.PositionTimes?.Length ?? 0) + (k.RotationTimes?.Length ?? 0) + (k.ScaleTimes?.Length ?? 0) + (k.VisibleTimes?.Length ?? 0) + (k.MaterialTimes?.Length ?? 0))):N0} · 재생 {t.Clips.Sum(c => c.Duration) / 60f:F1}분");
    foreach (var w in scene.Warnings) Console.WriteLine($"  경고: {w}");
}

/// <summary>저장소 루트(unity/Assets 가 있는 곳)를 위로 찾아 StreamingAssets/Scenes 로, 없으면 입력 옆</summary>
static string DefaultOutput(string input)
{
    var name = Path.GetFileNameWithoutExtension(input) + DtSceneJson.Extension;
    for (var d = new DirectoryInfo(Path.GetDirectoryName(input)!); d != null; d = d.Parent)
        if (Directory.Exists(Path.Combine(d.FullName, "unity", "Assets")))
            return Path.Combine(d.FullName, "unity", "Assets", "StreamingAssets", "Scenes", name);
    return Path.Combine(Path.GetDirectoryName(input)!, name);
}
