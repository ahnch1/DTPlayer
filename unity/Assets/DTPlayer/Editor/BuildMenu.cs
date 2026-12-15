using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DTPlayer.App.EditorTools
{
    /// <summary>
    /// 빌드: 메뉴 DTPlayer › Build 또는 명령줄
    ///   Unity.exe -batchmode -quit -projectPath unity -executeMethod DTPlayer.App.EditorTools.BuildMenu.BuildWindows
    /// 출력: unity/Builds/Windows/DTPlayer.exe + Converter/dtconvert.exe (저장소에 넣지 않음). StreamingAssets/Scenes 의 씬 파일이 함께 들어감
    /// </summary>
    public static class BuildMenu
    {
        [MenuItem("DTPlayer/Build/Windows")]
        public static void BuildWindows()
        {
            if (Build(BuildTarget.StandaloneWindows64, Path.Combine("Builds", "Windows", "DTPlayer.exe")))
                PublishConverter(Path.Combine("Builds", "Windows", "Converter"));
        }

        /// <summary>
        /// 변환기(dtconvert)를 빌드 옆 Converter/ 에 넣음 → 앱이 HTML 을 바로 열 수 있음 (.NET 8 런타임 · Edge 가 있는 PC).
        /// 실패해도 앱 빌드는 그대로 (경고)
        /// </summary>
        static void PublishConverter(string output)
        {
            var unity = Directory.GetParent(Application.dataPath)!.FullName;
            var project = Path.Combine(Directory.GetParent(unity)!.FullName, "src", "DTPlayer.Converter", "DTPlayer.Converter.csproj");
            var psi = new System.Diagnostics.ProcessStartInfo("dotnet", $"publish \"{project}\" -c Release -o \"{Path.Combine(unity, output)}\" --nologo")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            };
            try
            {
                using var p = System.Diagnostics.Process.Start(psi)!;
                var log = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode == 0) Debug.Log($"CONVERTER published → {output}");
                else Debug.LogWarning($"CONVERTER publish failed ({p.ExitCode}): {log}");
            }
            catch (System.Exception e) { Debug.LogWarning($"CONVERTER publish failed: {e.Message}"); }
        }

        static bool Build(BuildTarget target, string output)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(scenes, output, target, BuildOptions.None);
            var s = report.summary;
            Debug.Log($"BUILD {target}: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors → {output}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
            return s.result == BuildResult.Succeeded;
        }
    }
}
