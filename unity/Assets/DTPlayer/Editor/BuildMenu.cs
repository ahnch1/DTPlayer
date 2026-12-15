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
    /// 출력: unity/Builds/Windows/DTPlayer.exe (저장소에 넣지 않음). StreamingAssets/Scenes 의 씬 파일이 함께 들어감
    /// </summary>
    public static class BuildMenu
    {
        [MenuItem("DTPlayer/Build/Windows")]
        public static void BuildWindows() =>
            Build(BuildTarget.StandaloneWindows64, Path.Combine("Builds", "Windows", "DTPlayer.exe"));

        static void Build(BuildTarget target, string output)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(scenes, output, target, BuildOptions.None);
            var s = report.summary;
            Debug.Log($"BUILD {target}: {s.result}, {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors → {output}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
