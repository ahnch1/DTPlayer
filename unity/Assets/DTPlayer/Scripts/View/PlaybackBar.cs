#nullable enable
using System;
using System.Collections.Generic;
using DTPlayer.App.Render;
using DTPlayer.Core.Scene;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DTPlayer.App.View
{
    /// <summary>
    /// 공정 재생 막대 (임시 IMGUI, 화면 아래 가운데): 이전 · 재생/일시정지 · 다음 · 처음으로, 진행 막대(끌어서 이동), 속도, 지금 공정 이름 · 설명.
    /// 키: Space 재생/일시정지 · ← → 이전/다음 공정 · Home 처음으로
    /// </summary>
    public sealed class PlaybackBar : MonoBehaviour
    {
        StepPlayer player = null!;
        Func<DtTab?> tab = () => null;
        readonly List<Rect> screenRects = new List<Rect>();
        GUIStyle? button, small;
        float scale = 1f;

        public void Init(StepPlayer player, Func<DtTab?> tab) => (this.player, this.tab) = (player, tab);

        public bool Contains(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            foreach (var r in screenRects) if (r.Contains(p)) return true;
            return false;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || player == null || !player.HasClips) return;
            if (kb.spaceKey.wasPressedThisFrame) player.Playing = !player.Playing;
            if (kb.rightArrowKey.wasPressedThisFrame) player.Seek(player.Step + 1, 0f);
            if (kb.leftArrowKey.wasPressedThisFrame) player.Seek(player.Step - 1, 0f);
            if (kb.homeKey.wasPressedThisFrame) { player.Playing = false; player.Seek(0, 0f); }
        }

        void OnGUI()
        {
            screenRects.Clear();
            var t = tab();
            if (player == null || t == null || !player.HasClips || Ui.Hidden) return;
            scale = Ui.Scale;
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 13, normal = { textColor = Color.white }, hover = { textColor = Color.white } };
            small ??= new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, clipping = TextClipping.Clip, normal = { textColor = Color.white } };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var width = Screen.width / scale;
            var height = Screen.height / scale;

            const float w = 640f, h = 152f;
            var r = new Rect(Mathf.Max(8f, (width - 300f - w) / 2f), height - 34f - h, w, h);   // 오른쪽 패널(300)을 비켜 가운데
            Remember(r);
            GUI.Box(r, GUIContent.none);
            GUI.Box(r, GUIContent.none);
            var s = player.Step < t.Steps.Count ? t.Steps[player.Step] : null;
            var x = r.x + 8f;
            var y = r.y + 6f;
            GUI.Label(new Rect(x, y, w - 16f, 20f), $"공정 {s?.No ?? (player.Step + 1).ToString()} / {player.StepCount} · {s?.Name}", small);
            y += 20f;
            GUI.Label(new Rect(x, y, w - 16f, 52f), s == null ? "" : s.What + (s.Where.Length > 0 ? " — " + s.Where : ""), small);
            y += 54f;

            if (Button(new Rect(x, y, 34f, 26f), "이전")) player.Seek(player.Step - 1, 0f);
            if (Button(new Rect(x + 38f, y, 70f, 26f), player.Playing ? "일시정지" : "재생")) player.Playing = !player.Playing;
            if (Button(new Rect(x + 112f, y, 34f, 26f), "다음")) player.Seek(player.Step + 1, 0f);
            if (Button(new Rect(x + 150f, y, 56f, 26f), "처음")) { player.Playing = false; player.Seek(0, 0f); }
            var bar = new Rect(x + 214f, y + 8f, 250f, 16f);
            Remember(bar);
            var p = GUI.HorizontalSlider(bar, player.Progress, 0f, 1f);
            if (Mathf.Abs(p - player.Progress) > 1e-4f) { player.Playing = false; player.Progress = p; }
            GUI.Label(new Rect(x + 470f, y + 3f, 90f, 22f), $"{player.Time:F0} / {player.Duration:F0}초", small);
            var si = Array.IndexOf(StepPlayer.Speeds, player.Speed);
            if (Button(new Rect(x + 560f, y, 64f, 26f), $"{player.Speed:0.##}×"))
                player.Speed = StepPlayer.Speeds[(si + 1) % StepPlayer.Speeds.Length];
            y += 30f;
            GUI.Label(new Rect(x, y, w - 16f, 24f), "Space 재생 · ← → 공정 · 속도 버튼 = 0.25× … 32×", small);
        }

        bool Button(Rect r, string text)
        {
            Remember(r);
            return GUI.Button(r, text, button!);
        }

        void Remember(Rect r) => screenRects.Add(new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale));
    }
}
