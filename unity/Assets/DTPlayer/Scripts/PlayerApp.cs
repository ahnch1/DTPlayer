#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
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
    /// 앱 시작점: 씬이 비어 있어도 스스로 붙어서 카메라 · 조명 · 입력 · 화면 UI 를 만들고 트윈을 염.
    ///   처음 여는 것 = 명령줄 -dtScene 경로 (.dtscene.json 또는 .html) → 없으면 보관함 · 앱의 가장 최근 것.
    ///   열기 = (HTML 이면 TwinSources 가 변환) → 백그라운드에서 JSON 읽기 → SceneBuilder 갈아 끼움 → 공정 재생기 묶기.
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
        StepPlayer? player;
        PlaybackBar? playback;
        OpenPanel? openPanel;
        DtScene? scene;
        string loadStatus = "씬 읽는 중…";
        bool loading;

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
            TwinSources.Init();
            cam = Camera.main != null ? Camera.main : new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            cam.fieldOfView = 38f;   // HTML 트윈과 같은 세로 시야각
            SceneLighting.Setup(cam);
            SceneLighting.SetShadows(SceneLighting.DefaultShadows);
            CreateUi();

            var first = Arg("-dtScene") ?? TwinSources.List().FirstOrDefault()?.Path;
            if (first == null)
            {
                loadStatus = $"열 트윈 없음: {TwinSources.LibraryFolder} 에 HTML 을 넣거나 -dtScene 경로 (O = 열기)";
                Debug.LogWarning(loadStatus);
                yield break;
            }
            yield return Load(first);
            if (scene != null) ApplyCommandLine();
        }

        void CreateUi()
        {
            rig = cam!.gameObject.AddComponent<CameraRig>();
            rig.Init(new Bounds(Vector3.up, Vector3.one * 4f));
            labels = gameObject.AddComponent<LabelOverlay>();
            labels.Init(cam, () => scene != null && builder != null && builder.ActiveTab >= 0 ? scene.Tabs[builder.ActiveTab].Labels : (IReadOnlyList<DtLabel>)Array.Empty<DtLabel>());
            player = gameObject.AddComponent<StepPlayer>();
            playback = gameObject.AddComponent<PlaybackBar>();
            playback.Init(player, () => scene != null && builder != null && builder.ActiveTab >= 0 ? scene.Tabs[builder.ActiveTab] : null);
            openPanel = gameObject.AddComponent<OpenPanel>();
            openPanel.Init(path => StartCoroutine(Load(path)));
            hud = gameObject.AddComponent<PlayerHud>();
            hud.Player = player;
            hud.OpenRequested = () => openPanel.IsOpen = !openPanel.IsOpen;
            var input = gameObject.AddComponent<ViewerInput>();
            input.Init(rig, p => hud.Contains(p) || playback.Contains(p) || openPanel.Contains(p));
            input.Clicked += Click;
        }

        /// <summary>트윈 열기 (HTML 이면 변환부터). 실패하면 지금 보던 것을 그대로 둠</summary>
        public IEnumerator Load(string path)
        {
            if (loading) yield break;
            loading = true;
            var started = Time.realtimeSinceStartup;
            void Progress(string s) => loadStatus = $"{Path.GetFileName(path)}: {s}";
            Progress("여는 중…");
            openPanel!.Busy = loadStatus;
            var task = Task.Run(async () =>
            {
                var file = await TwinSources.EnsureSceneAsync(path, Progress);
                Progress("씬 읽는 중…");
                using var reader = new StreamReader(file, System.Text.Encoding.UTF8);
                return (file, DtSceneJson.Read(reader));
            });
            while (!task.IsCompleted)
            {
                openPanel.Busy = loadStatus;
                yield return null;
            }
            openPanel.Busy = "";
            loading = false;
            if (task.Exception != null)
            {
                loadStatus = $"열지 못함: {task.Exception.GetBaseException().Message} ({path})";
                Debug.LogError(loadStatus);
                yield break;
            }
            var (file, s) = task.Result;
            Debug.Log($"씬 열기: {file} ({(Time.realtimeSinceStartup - started) * 1000f:F0} ms) · {s.Title} · {SceneStats.Of(s)}");
            foreach (var w in s.Warnings) Debug.LogWarning($"씬: {w}");
            builder?.Dispose();
            scene = s;
            builder = new SceneBuilder(s, transform);
            hud!.Scene = s;
            hud.Init(rig!, labels!, s, () => Math.Max(0, builder.ActiveTab), ShowTab, ShowView, on => builder.SetCut(on), Status);
            ShowTab(0);
            rig!.SnapToGoal();
        }

        /// <summary>탭 전환: 만들고(처음만) 켜고, 배경 · 카메라(HTML 등각 시점, 없으면 전체 보기) · 공정 재생기</summary>
        public void ShowTab(int index)
        {
            if (builder == null || rig == null || scene == null || index < 0 || index >= scene.Tabs.Count) return;
            builder.Show(index);
            var t = scene.Tabs[index];
            SceneLighting.SetBackground(t.Background != null ? MaterialFactory.ParseColor(t.Background) : SceneLighting.Background);
            hud?.ResetForTab();
            player?.Bind(builder, t);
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
            var busy = loading ? $" · {loadStatus}" : "";
            return $"{AppInfo.Title} · {scene.Title} · {t.Name}{(scene.Edition.Length > 0 ? " · " + scene.Edition : "")} · 원본 {scene.Source.File} ({scene.Source.ConvertedAt}){busy}";
        }

        void OnGUI()
        {
            if (scene != null || Ui.Hidden) return;
            GUI.Label(new Rect(12f, 12f, Screen.width - 24f, 60f), loadStatus + "   (O = 열기)");
        }

        void OnDestroy() => builder?.Dispose();

        static Vector3 ToVector(float[] a) => new Vector3(a[0], a[1], a[2]);
    }
}
