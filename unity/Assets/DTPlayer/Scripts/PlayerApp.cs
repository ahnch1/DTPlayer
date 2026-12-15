#nullable enable
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DTPlayer.App.Render;
using DTPlayer.App.View;
using DTPlayer.Core;
using DTPlayer.Core.Scene;
using DTPlayer.Core.View;
using UnityEngine;

namespace DTPlayer.App
{
    /// <summary>
    /// 앱 시작점: 씬이 비어 있어도 스스로 붙어서
    ///   트윈 씬(.dtscene.json: 명령줄 -dtScene 경로, 없으면 StreamingAssets/Scenes 의 첫 파일)을 백그라운드에서 읽고
    ///   → 탭별 GameObject (SceneBuilder) → 카메라 · 입력 · 조명 · 라벨 · 화면 버튼 · 부품 정보.
    /// 명령줄은 PlayerApp.CommandLine.cs.
    /// </summary>
    public sealed partial class PlayerApp : MonoBehaviour
    {
        public const string SceneFolder = "Scenes";

        SceneBuilder? builder;
        CameraRig? rig;
        Camera? cam;
        PlayerHud? hud;
        LabelOverlay? labels;
        DtScene? scene;
        string loadStatus = "씬 읽는 중…";
        string sceneFile = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<PlayerApp>() == null) new GameObject("DTPlayer").AddComponent<PlayerApp>();
        }

        IEnumerator Start()
        {
            Debug.Log($"{AppInfo.Title} 시작");
            Application.targetFrameRate = 60;
            AppSettings.ApplyStartup(Environment.GetCommandLineArgs().Any(a => a.StartsWith("-screen-", StringComparison.OrdinalIgnoreCase)));
            cam = Camera.main != null ? Camera.main : new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            cam.fieldOfView = 38f;   // HTML 트윈과 같은 세로 시야각
            SceneLighting.Setup(cam);
            SceneLighting.SetShadows(SceneLighting.DefaultShadows);

            sceneFile = Arg("-dtScene") ?? FindDefaultScene() ?? "";
            if (sceneFile.Length == 0)
            {
                loadStatus = $"씬 파일 없음: StreamingAssets/{SceneFolder} 에 {DtSceneJson.Extension} 를 넣거나 -dtScene 경로 (변환: dtconvert convert 파일.html)";
                Debug.LogError(loadStatus);
                yield break;
            }
            var started = Time.realtimeSinceStartup;
            var task = Task.Run(() =>
            {
                using var reader = new StreamReader(sceneFile, System.Text.Encoding.UTF8);
                return DtSceneJson.Read(reader);
            });
            while (!task.IsCompleted) yield return null;
            if (task.Exception != null)
            {
                loadStatus = $"씬을 읽지 못함: {task.Exception.GetBaseException().Message} ({sceneFile})";
                Debug.LogError(loadStatus);
                yield break;
            }
            scene = task.Result;
            Debug.Log($"씬 열기: {sceneFile} ({(Time.realtimeSinceStartup - started) * 1000f:F0} ms) · {scene.Title} · {SceneStats.Of(scene)}");
            foreach (var w in scene.Warnings) Debug.LogWarning($"씬: {w}");
            Setup(scene);
            ApplyCommandLine();
        }

        void Setup(DtScene s)
        {
            builder = new SceneBuilder(s, transform);
            rig = cam!.gameObject.AddComponent<CameraRig>();
            labels = gameObject.AddComponent<LabelOverlay>();
            labels.Init(cam, () => builder.ActiveTab >= 0 ? (System.Collections.Generic.IReadOnlyList<DtLabel>)s.Tabs[builder.ActiveTab].Labels : Array.Empty<DtLabel>());
            hud = gameObject.AddComponent<PlayerHud>();
            hud.Init(rig, labels, s, () => Math.Max(0, builder.ActiveTab), ShowTab, ShowView, on => builder.SetCut(on), Status);
            var input = gameObject.AddComponent<ViewerInput>();
            input.Init(rig, p => hud.Contains(p));
            input.Clicked += Click;
            ShowTab(0);
            rig.SnapToGoal();
        }

        /// <summary>탭 전환: 만들고(처음만) 켜고, 배경 · 카메라(HTML 등각 시점, 없으면 전체 보기)</summary>
        public void ShowTab(int index)
        {
            if (builder == null || rig == null || scene == null || index < 0 || index >= scene.Tabs.Count) return;
            builder.Show(index);
            var t = scene.Tabs[index];
            SceneLighting.SetBackground(t.Background != null ? MaterialFactory.ParseColor(t.Background) : SceneLighting.Background);
            hud?.ResetForTab();
            rig.SetBounds(builder.ActiveBounds());
            if (t.Views.ContainsKey("iso")) ShowView("iso");
            else { rig.SetPreset(ViewPreset.Iso); rig.Fit(); }
        }

        public void ShowView(string key)
        {
            if (builder == null || rig == null || scene == null || builder.ActiveTab < 0) return;
            if (!scene.Tabs[builder.ActiveTab].Views.TryGetValue(key, out var v)) return;
            rig.LookAt(ToVector(v.Position), ToVector(v.Target));
        }

        void Click(Vector2 screenPos)
        {
            if (builder == null || cam == null || hud == null) return;
            var hit = Picker.Pick(builder, cam, screenPos);
            hud.Picked = hit?.Info;
            if (hit is { } h) Debug.Log($"클릭: {h.Node.name} → {h.Info?.Name ?? "(정보 없음)"}");
        }

        string Status()
        {
            if (scene == null || builder == null) return loadStatus;
            var t = scene.Tabs[Math.Max(0, builder.ActiveTab)];
            return $"{AppInfo.Title} · {scene.Title} · {t.Name}{(scene.Edition.Length > 0 ? " · " + scene.Edition : "")} · 원본 {scene.Source.File} ({scene.Source.ConvertedAt})";
        }

        void OnGUI()
        {
            if (scene != null || Ui.Hidden) return;
            GUI.Label(new Rect(12f, 12f, Screen.width - 24f, 60f), loadStatus);
        }

        void OnDestroy() => builder?.Dispose();

        static Vector3 ToVector(float[] a) => new Vector3(a[0], a[1], a[2]);

        /// <summary>StreamingAssets/Scenes 의 첫 .dtscene.json (이름 순)</summary>
        static string? FindDefaultScene()
        {
            var dir = Path.Combine(Application.streamingAssetsPath, SceneFolder);
            if (!Directory.Exists(dir)) return null;
            return Directory.GetFiles(dir, "*" + DtSceneJson.Extension).OrderBy(f => f, StringComparer.Ordinal).FirstOrDefault();
        }
    }
}
