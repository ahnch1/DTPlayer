#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DTPlayer.Core.Scene;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DTPlayer.App
{
    /// <summary>
    /// 열 수 있는 트윈 찾기 · HTML 자동 변환.
    ///   보관함 = 문서\DTPlayer (HTML 이나 .dtscene.json 을 넣으면 목록에 나옴) + StreamingAssets/Scenes (앱에 들어 있는 것)
    ///   HTML 은 변환기(dtconvert)로 persistentDataPath/Converted 에 변환해 두고, HTML 이 더 새것일 때만 다시 변환.
    ///   변환기 위치: -dtConverter 경로 → 실행 파일 옆 Converter/dtconvert(.exe) → (편집기) 저장소 src/DTPlayer.Converter/bin/*/net8.0
    /// </summary>
    public static class TwinSources
    {
        public sealed class Entry
        {
            public string Path = "";
            public string Name = "";
            public string Where = "";
            public bool IsHtml;
            public DateTime Modified;
        }

        // Unity API (Application.*) 는 주 스레드에서만 → Init 에서 한 번 읽어 둠 (변환은 백그라운드에서 돎)
        static string persistent = "", dataPath = "", streaming = "";
        static bool windows;

        /// <summary>주 스레드에서 시작할 때 한 번</summary>
        public static void Init()
        {
            persistent = Application.persistentDataPath;
            dataPath = Application.dataPath;
            streaming = Application.streamingAssetsPath;
            windows = Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor;
        }

        public static string LibraryFolder
        {
            get
            {
                var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                return windows && docs.Length > 0 ? System.IO.Path.Combine(docs, "DTPlayer") : System.IO.Path.Combine(persistent, "Library");
            }
        }

        public static string CacheFolder => System.IO.Path.Combine(persistent, "Converted");

        public static bool IsHtml(string path) =>
            path.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".htm", StringComparison.OrdinalIgnoreCase);

        /// <summary>보관함 + 앱에 든 씬 (최근에 바뀐 것부터)</summary>
        public static List<Entry> List()
        {
            var list = new List<Entry>();
            void Add(string dir, string where)
            {
                if (!Directory.Exists(dir)) return;
                foreach (var f in Directory.GetFiles(dir))
                {
                    var html = IsHtml(f);
                    if (!html && !f.EndsWith(DtSceneJson.Extension, StringComparison.OrdinalIgnoreCase)) continue;
                    var name = System.IO.Path.GetFileName(f);
                    name = html ? System.IO.Path.GetFileNameWithoutExtension(name) : name.Substring(0, name.Length - DtSceneJson.Extension.Length);
                    list.Add(new Entry { Path = f, Name = name, Where = where, IsHtml = html, Modified = File.GetLastWriteTime(f) });
                }
            }
            try { Directory.CreateDirectory(LibraryFolder); } catch (Exception e) { Debug.LogWarning($"보관함 폴더: {e.Message}"); }
            Add(LibraryFolder, "보관함");
            Add(System.IO.Path.Combine(streaming, PlayerApp.SceneFolder), "앱");
            return list.OrderByDescending(e => e.Modified).ToList();
        }

        /// <summary>HTML 이면 변환된 캐시 경로 (필요하면 변환), 씬 파일이면 그대로</summary>
        public static async Task<string> EnsureSceneAsync(string path, Action<string> progress)
        {
            if (!IsHtml(path)) return path;
            Directory.CreateDirectory(CacheFolder);
            var cache = System.IO.Path.Combine(CacheFolder, System.IO.Path.GetFileNameWithoutExtension(path) + DtSceneJson.Extension);
            if (File.Exists(cache) && File.GetLastWriteTimeUtc(cache) >= File.GetLastWriteTimeUtc(path) && IsCurrentFormat(cache))
            {
                progress("변환해 둔 것 사용");
                return cache;
            }
            var exe = FindConverter() ?? throw new FileNotFoundException("변환기(dtconvert)를 찾지 못함 — 앱 폴더의 Converter 또는 -dtConverter 경로");
            progress("HTML 변환 중… (headless Edge)");
            await RunAsync(exe, new[] { "convert", path, "-o", cache }, progress);
            return cache;
        }

        /// <summary>캐시 파일의 형식 판이 이 앱과 같은지 (앞부분만 읽음)</summary>
        static bool IsCurrentFormat(string file)
        {
            try
            {
                var buf = new char[256];
                using var r = new StreamReader(file, Encoding.UTF8);
                var n = r.Read(buf, 0, buf.Length);
                return new string(buf, 0, n).Contains($"\"version\":{DtScene.CurrentVersion}");
            }
            catch (IOException) { return false; }
        }

        public static string? FindConverter()
        {
            var exe = windows ? "dtconvert.exe" : "dtconvert";
            var candidates = new List<string>();
            if (Arg("-dtConverter") is { } a) candidates.Add(a);
            var appDir = System.IO.Path.GetDirectoryName(dataPath) ?? "";     // 플레이어: 실행 파일 폴더, 편집기: unity/
            candidates.Add(System.IO.Path.Combine(appDir, "Converter", exe));
            var repo = System.IO.Path.GetDirectoryName(appDir) ?? "";
            foreach (var cfg in new[] { "Release", "Debug", "Build" })
                candidates.Add(System.IO.Path.Combine(repo, "src", "DTPlayer.Converter", "bin", cfg, "net8.0", exe));
            return candidates.FirstOrDefault(File.Exists);
        }

        static Task RunAsync(string exe, string[] args, Action<string> progress)
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                Arguments = string.Join(" ", args.Select(Quote)),
            };
            var done = new TaskCompletionSource<bool>();
            var err = new StringBuilder();
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            p.OutputDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) { Debug.Log($"dtconvert: {e.Data}"); progress(e.Data!.Trim()); } };
            p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) err.AppendLine(e.Data); };
            p.Exited += (_, _) =>
            {
                if (p.ExitCode == 0) done.TrySetResult(true);
                else done.TrySetException(new InvalidOperationException($"변환 실패 (코드 {p.ExitCode}): {err.ToString().Trim()}"));
                p.Dispose();
            };
            if (!p.Start()) throw new InvalidOperationException("변환기를 실행하지 못함");
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return done.Task;
        }

        static string Quote(string a) => a.Length > 0 && a.IndexOfAny(new[] { ' ', '"', '\t' }) < 0 ? a : "\"" + a.Replace("\"", "\\\"") + "\"";

        static string? Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
