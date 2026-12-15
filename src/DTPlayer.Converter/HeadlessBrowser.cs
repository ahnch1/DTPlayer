using System.Diagnostics;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DTPlayer.Converter;

/// <summary>
/// headless Edge / Chrome 을 띄우고 DevTools 프로토콜(CDP, 웹소켓)로 페이지를 열어 스크립트를 실행.
///   임시 프로필 폴더를 쓰고 끝나면 브라우저를 끄고 폴더를 지움. 사용자 브라우저 · 프로필은 건드리지 않음.
/// </summary>
public sealed class HeadlessBrowser : IAsyncDisposable
{
    readonly Process process;
    readonly string profileDir;
    readonly ClientWebSocket socket = new();
    int nextId;

    HeadlessBrowser(Process process, string profileDir) => (this.process, this.profileDir) = (process, profileDir);

    public static readonly string[] KnownPaths =
    {
        @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
        @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
        @"C:\Program Files\Google\Chrome\Application\chrome.exe",
        @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
        "/usr/bin/microsoft-edge", "/usr/bin/google-chrome", "/usr/bin/chromium",
        "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge",
        "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
    };

    public static string? Find(string? preferred) =>
        !string.IsNullOrEmpty(preferred) ? (File.Exists(preferred) ? preferred : null) : KnownPaths.FirstOrDefault(File.Exists);

    public static async Task<HeadlessBrowser> LaunchAsync(string exe, TimeSpan timeout)
    {
        var profile = Path.Combine(Path.GetTempPath(), "dtplayer-cdp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(profile);
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true,
        };
        foreach (var a in new[]
        {
            "--headless=new", "--remote-debugging-port=0", "--user-data-dir=" + profile, "--no-first-run", "--no-default-browser-check",
            "--disable-extensions", "--disable-background-networking", "--disable-sync", "--allow-file-access-from-files",
            "--use-angle=swiftshader", "--enable-unsafe-swiftshader", "--window-size=1280,800", "about:blank",
        }) psi.ArgumentList.Add(a);
        var p = Process.Start(psi) ?? throw new InvalidOperationException("브라우저를 실행하지 못함");
        p.OutputDataReceived += (_, _) => { };
        p.ErrorDataReceived += (_, _) => { };
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        var b = new HeadlessBrowser(p, profile);
        try
        {
            var port = await WaitForPortAsync(profile, p, timeout);
            var ws = await PageSocketAsync(port, timeout);
            await b.socket.ConnectAsync(new Uri(ws), CancellationToken.None);
            return b;
        }
        catch
        {
            await b.DisposeAsync();
            throw;
        }
    }

    static async Task<int> WaitForPortAsync(string profile, Process p, TimeSpan timeout)
    {
        var file = Path.Combine(profile, "DevToolsActivePort");
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (p.HasExited) throw new InvalidOperationException($"브라우저가 바로 끝남 (코드 {p.ExitCode})");
            if (File.Exists(file))
            {
                try
                {
                    var first = File.ReadAllLines(file).FirstOrDefault();
                    if (int.TryParse(first, out var port)) return port;
                }
                catch (IOException) { }
            }
            await Task.Delay(100);
        }
        throw new TimeoutException("브라우저 DevTools 포트를 찾지 못함");
    }

    static async Task<string> PageSocketAsync(int port, TimeSpan timeout)
    {
        using var http = new HttpClient { Timeout = timeout };
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            var list = JsonNode.Parse(await http.GetStringAsync($"http://127.0.0.1:{port}/json/list"))!.AsArray();
            var page = list.FirstOrDefault(n => (string?)n!["type"] == "page");
            if (page?["webSocketDebuggerUrl"] is { } url) return (string)url!;
            await Task.Delay(100);
        }
        throw new TimeoutException("브라우저 페이지를 찾지 못함");
    }

    /// <summary>CDP 명령 하나 보내고 그 결과(result) 받기. 오는 이벤트는 버림</summary>
    public async Task<JsonNode> SendAsync(string method, JsonObject? args, TimeSpan timeout)
    {
        var id = Interlocked.Increment(ref nextId);
        var msg = new JsonObject { ["id"] = id, ["method"] = method, ["params"] = args ?? new JsonObject() };
        var bytes = Encoding.UTF8.GetBytes(msg.ToJsonString());
        using var cts = new CancellationTokenSource(timeout);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, cts.Token);
        while (true)
        {
            var text = await ReceiveAsync(cts.Token);
            var node = JsonNode.Parse(text)!;
            if ((int?)node["id"] != id) continue;
            if (node["error"] is { } err) throw new InvalidOperationException($"CDP {method}: {err.ToJsonString()}");
            return node["result"]!;
        }
    }

    async Task<string> ReceiveAsync(CancellationToken ct)
    {
        var buffer = new byte[1 << 20];
        using var ms = new MemoryStream();
        while (true)
        {
            var r = await socket.ReceiveAsync(buffer, ct);
            if (r.MessageType == WebSocketMessageType.Close) throw new InvalidOperationException("브라우저 연결이 끊김");
            ms.Write(buffer, 0, r.Count);
            if (r.EndOfMessage) return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
        }
    }

    /// <summary>식을 실행하고 값을 받음 (Promise 면 기다림). 예외면 메시지와 함께 실패</summary>
    public async Task<JsonNode?> EvaluateAsync(string expression, TimeSpan timeout)
    {
        var r = await SendAsync("Runtime.evaluate", new JsonObject
        {
            ["expression"] = expression, ["returnByValue"] = true, ["awaitPromise"] = true,
        }, timeout);
        if (r["exceptionDetails"] is { } ex)
            throw new InvalidOperationException("페이지 스크립트 오류: " + (ex["exception"]?["description"] ?? ex["text"])?.ToString());
        return r["result"]?["value"];
    }

    public Task NavigateAsync(string url, TimeSpan timeout) =>
        SendAsync("Page.navigate", new JsonObject { ["url"] = url }, timeout);

    /// <summary>조건 식이 참이 될 때까지 기다림</summary>
    public async Task WaitUntilAsync(string condition, TimeSpan timeout)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            try
            {
                if (await EvaluateAsync($"!!({condition})", TimeSpan.FromSeconds(10)) is JsonValue v && v.GetValue<bool>()) return;
            }
            catch (InvalidOperationException) { }   // 이동 중에는 실행 문맥이 바뀌어 실패할 수 있음
            await Task.Delay(200);
        }
        throw new TimeoutException($"페이지 준비를 기다리다 시간 초과: {condition}");
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (socket.State == WebSocketState.Open)
                await SendAsync("Browser.close", null, TimeSpan.FromSeconds(3));
        }
        catch { }
        socket.Dispose();
        try { if (!process.WaitForExit(5000)) process.Kill(true); } catch { }
        process.Dispose();
        for (var i = 0; i < 10; i++)
        {
            try { if (Directory.Exists(profileDir)) Directory.Delete(profileDir, true); break; }
            catch (IOException) { await Task.Delay(300); }
            catch (UnauthorizedAccessException) { await Task.Delay(300); }
        }
    }
}
