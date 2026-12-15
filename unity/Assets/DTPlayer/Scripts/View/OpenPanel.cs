#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DTPlayer.App.View
{
    /// <summary>
    /// 트윈 열기 창 (임시 IMGUI, 키 O): 보관함(문서\DTPlayer) · 앱에 든 씬 목록 → 누르면 열기 (HTML 은 변환 뒤).
    /// 보관함은 3초마다 다시 보고, 새 HTML · 씬이 생기면 위쪽 알림 "새 트윈 … 열기".
    /// </summary>
    public sealed class OpenPanel : MonoBehaviour
    {
        const float PollSeconds = 3f;

        Action<string> open = _ => { };
        List<TwinSources.Entry> entries = new List<TwinSources.Entry>();
        readonly HashSet<string> known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        TwinSources.Entry? fresh;
        readonly List<Rect> screenRects = new List<Rect>();
        GUIStyle? button, small;
        Vector2 scroll;
        float scale = 1f, nextPoll;

        public bool IsOpen { get; set; }

        /// <summary>변환 · 읽기 진행 (비어 있으면 숨김)</summary>
        public string Busy { get; set; } = "";

        public void Init(Action<string> open)
        {
            this.open = open;
            Refresh();
            foreach (var e in entries) known.Add(e.Path);   // 시작 때 있던 것은 알림 안 함
        }

        public bool Contains(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            foreach (var r in screenRects) if (r.Contains(p)) return true;
            return false;
        }

        void Refresh()
        {
            entries = TwinSources.List();
            foreach (var e in entries)
                if (known.Add(e.Path) && e.Where == "보관함") fresh = e;   // 새로 들어온 것
        }

        void Update()
        {
            if (Time.unscaledTime >= nextPoll)
            {
                nextPoll = Time.unscaledTime + PollSeconds;
                Refresh();
            }
            var kb = Keyboard.current;
            if (kb != null && kb.oKey.wasPressedThisFrame && !kb.ctrlKey.isPressed) IsOpen = !IsOpen;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) IsOpen = false;
        }

        void Choose(TwinSources.Entry e)
        {
            IsOpen = false;
            if (fresh == e) fresh = null;
            open(e.Path);
        }

        void OnGUI()
        {
            screenRects.Clear();
            if (Ui.Hidden) return;
            scale = Ui.Scale;
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 13, alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white }, hover = { textColor = Color.white } };
            small ??= new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = Color.white } };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var width = Screen.width / scale;
            var height = Screen.height / scale;

            if (Busy.Length > 0) Box(new Rect((width - 520f) / 2f, height / 2f - 30f, 520f, 60f), Busy);
            if (fresh != null && !IsOpen)
            {
                var r = new Rect((width - 460f) / 2f, 112f, 460f, 34f);
                Box(r, "");
                GUI.Label(new Rect(r.x + 8f, r.y + 8f, 300f, 20f), $"새 트윈: {fresh.Name}", small);
                if (Button(new Rect(r.xMax - 140f, r.y + 5f, 64f, 24f), "열기")) Choose(fresh);
                if (Button(new Rect(r.xMax - 72f, r.y + 5f, 64f, 24f), "닫기")) fresh = null;
            }
            if (!IsOpen) return;

            const float w = 620f;
            var h = Mathf.Min(520f, height - 160f);
            var p = new Rect((width - w) / 2f, 120f, w, h);
            Box(p, "");
            var x = p.x + 10f;
            var y = p.y + 8f;
            GUI.Label(new Rect(x, y, w - 200f, 20f), $"트윈 열기 — HTML 을 보관함에 넣으면 여기 나옴 ({TwinSources.LibraryFolder})", small);
            if (Button(new Rect(p.xMax - 178f, y - 2f, 90f, 24f), "폴더 열기")) Application.OpenURL("file:///" + TwinSources.LibraryFolder.Replace('\\', '/'));
            if (Button(new Rect(p.xMax - 82f, y - 2f, 72f, 24f), "닫기")) IsOpen = false;
            y += 30f;
            var view = new Rect(x, y, w - 20f, h - 50f);
            var content = new Rect(0f, 0f, view.width - 18f, Mathf.Max(1, entries.Count) * 30f);
            Remember(view);
            scroll = GUI.BeginScrollView(view, scroll, content);
            if (entries.Count == 0) GUI.Label(new Rect(0f, 0f, content.width, 24f), "없음 — 보관함 폴더에 HTML 트윈을 넣으세요", small);
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var text = $"{(e.IsHtml ? "HTML" : "씬")} · {e.Name}   [{e.Where} · {e.Modified:yyyy-MM-dd HH:mm}]";
                if (GUI.Button(new Rect(0f, i * 30f, content.width, 26f), text, button)) Choose(e);
            }
            GUI.EndScrollView();
        }

        void Box(Rect r, string text)
        {
            Remember(r);
            GUI.Box(r, GUIContent.none);
            GUI.Box(r, GUIContent.none);
            if (text.Length > 0) GUI.Label(new Rect(r.x + 10f, r.y + 8f, r.width - 20f, r.height - 16f), text, small);
        }

        bool Button(Rect r, string text)
        {
            Remember(r);
            return GUI.Button(r, text, button!);
        }

        void Remember(Rect r) => screenRects.Add(new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale));
    }
}
