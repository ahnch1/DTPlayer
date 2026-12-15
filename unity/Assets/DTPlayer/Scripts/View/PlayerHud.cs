#nullable enable
using System;
using System.Collections.Generic;
using DTPlayer.Core.Scene;
using DTPlayer.Core.View;
using UnityEngine;

namespace DTPlayer.App.View
{
    /// <summary>
    /// 화면 버튼 (임시 IMGUI, LEGOBuilder ViewerHud 이식): 위 = 탭 · 시점(공통 프리셋 + HTML 시점) · 전체 보기 · 원근/직교,
    /// 오른쪽 = 라벨 · 코드명 · 절개 · 공정 목록 (누르면 그 공정으로, 재생은 PlaybackBar), 왼쪽 아래 = 클릭한 부품 정보, 맨 아래 = 상태 줄.
    /// </summary>
    public sealed class PlayerHud : MonoBehaviour
    {
        static readonly ViewPreset[] Presets =
            { ViewPreset.Iso, ViewPreset.Front, ViewPreset.Back, ViewPreset.Left, ViewPreset.Right, ViewPreset.Top, ViewPreset.Bottom };

        /// <summary>HTML 시점 이름 → 버튼 글</summary>
        static readonly (string Key, string Label)[] TabViews =
        {
            ("iso", "등각"), ("front", "정면"), ("rear", "후면"), ("side", "측면"), ("top", "평면"), ("deck", "덱"),
            ("gantry", "갠트리"), ("portL", "포트 좌"), ("portR", "포트 우"), ("amr", "AMR"), ("store", "스토리지"),
        };

        CameraRig rig = null!;
        LabelOverlay labels = null!;
        DtScene scene = null!;
        Func<int> activeTab = () => 0;
        Action<int> selectTab = _ => { };
        Action<string> selectView = _ => { };
        Action<bool> setCut = _ => { };
        Func<string> status = () => "";
        readonly List<Rect> screenRects = new List<Rect>();
        GUIStyle? button, selected, label, small, box, stepButton, stepSelected;
        float scale = 1f;
        Vector2 stepScroll;
        int step = -1;
        bool cut, panelOpen = true;

        /// <summary>공정 재생기 (있으면 목록에서 지금 공정 표시 · 누르면 이동)</summary>
        public Render.StepPlayer? Player { get; set; }

        /// <summary>다른 씬 파일을 열었을 때</summary>
        public DtScene Scene { get => scene; set { scene = value; ResetForTab(); } }

        /// <summary>열기 버튼 (없으면 숨김)</summary>
        public Action? OpenRequested { get; set; }

        /// <summary>클릭한 부품 정보 (없으면 숨김)</summary>
        public DtInfo? Picked { get; set; }

        public void Init(CameraRig rig, LabelOverlay labels, DtScene scene, Func<int> activeTab, Action<int> selectTab,
            Action<string> selectView, Action<bool> setCut, Func<string> status)
        {
            (this.rig, this.labels, this.scene, this.activeTab, this.selectTab, this.selectView, this.setCut, this.status) =
                (rig, labels, scene, activeTab, selectTab, selectView, setCut, status);
        }

        public bool Cut { get => cut; set { cut = value; setCut(value); } }

        /// <summary>탭이 바뀌면 공정 선택 · 절개 · 정보를 처음으로</summary>
        public void ResetForTab()
        {
            step = -1;
            stepScroll = Vector2.zero;
            cut = false;
            Picked = null;
        }

        /// <summary>입력 위치(아래가 0인 화면 좌표)가 버튼 · 창 위인지</summary>
        public bool Contains(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            foreach (var r in screenRects) if (r.Contains(p)) return true;
            return false;
        }

        void OnGUI()
        {
            screenRects.Clear();
            if (rig == null || Ui.Hidden) return;
            scale = Ui.Scale;
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 13, normal = { textColor = Color.white }, hover = { textColor = Color.white }, active = { textColor = Color.white } };
            selected ??= new GUIStyle(button) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.2f) }, hover = { textColor = new Color(1f, 0.85f, 0.2f) } };
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = new Color(0.1f, 0.12f, 0.15f) } };
            small ??= new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = Color.white } };
            box ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft };
            stepButton ??= new GUIStyle(button) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            stepSelected ??= new GUIStyle(selected) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var width = Screen.width / scale;
            var height = Screen.height / scale;

            const float h = 28f, gap = 4f, x0 = 8f;
            var tab = activeTab();
            var t = scene.Tabs[tab];
            // 1줄: 탭
            float x = x0, y = 8f;
            for (var i = 0; i < scene.Tabs.Count; i++)
            {
                var w = Mathf.Max(80f, button.CalcSize(new GUIContent(scene.Tabs[i].Name)).x + 16f);
                if (Button(new Rect(x, y, w, h), scene.Tabs[i].Name, i == tab) && i != tab) selectTab(i);
                x += w + gap;
            }
            if (OpenRequested != null && Button(new Rect(x + gap * 3, y, 84f, h), "열기 (O)")) OpenRequested();
            // 2줄: 공통 시점 + 전체 보기 + 원근/직교
            x = x0; y += h + gap;
            foreach (var preset in Presets)
            {
                if (Button(new Rect(x, y, 52f, h), ViewMath.Label(preset))) rig.SetPreset(preset);
                x += 52f + gap;
            }
            x += gap * 2;
            if (Button(new Rect(x, y, 80f, h), "전체 보기 F")) rig.Fit();
            x += 80f + gap;
            if (Button(new Rect(x, y, 96f, h), rig.Orthographic ? "직교 → 원근 P" : "원근 → 직교 P")) rig.ToggleProjection();
            // 3줄: 이 탭의 HTML 시점
            x = x0; y += h + gap;
            GUI.Label(new Rect(x, y + 5f, 72f, h), "HTML 시점", label);
            x += 76f;
            foreach (var (key, text) in TabViews)
            {
                if (!t.Views.ContainsKey(key)) continue;
                var w = Mathf.Max(48f, button.CalcSize(new GUIContent(text)).x + 12f);
                if (Button(new Rect(x, y, w, h), text)) selectView(key);
                x += w + gap;
            }

            if (panelOpen) SidePanel(t, width, height);
            else if (Button(new Rect(width - 88f, 8f, 80f, h), "패널 열기")) panelOpen = true;
            if (Picked != null) InfoPanel(Picked, height);
            GUI.Label(new Rect(x0, height - 26f, width - 16f, 22f), status(), label);
        }

        void SidePanel(DtTab t, float width, float height)
        {
            const float w = 280f, h = 26f;
            var x = width - w - 8f;
            var y = 8f;
            var panelHeight = height - 48f;
            var r = new Rect(x, y, w, panelHeight);
            Remember(r);
            GUI.Box(r, GUIContent.none);
            GUI.Box(r, GUIContent.none);
            x += 8f; y += 6f;
            var inner = w - 16f;
            if (Button(new Rect(x + inner - 60f, y, 60f, 22f), "닫기")) panelOpen = false;
            GUI.Label(new Rect(x, y, inner - 64f, 22f), "라벨 · 표시", small);
            y += 28f;
            labels.Essential = Toggle(new Rect(x, y, inner / 2f, h), labels.Essential, "필수 라벨");
            labels.Code = Toggle(new Rect(x + inner / 2f, y, inner / 2f, h), labels.Code, "코드명");
            y += h + 2f;
            labels.Size = Toggle(new Rect(x, y, inner / 2f, h), labels.Size, "크기 라벨");
            labels.Other = Toggle(new Rect(x + inner / 2f, y, inner / 2f, h), labels.Other, "기타 라벨");
            y += h + 2f;
            var c = Toggle(new Rect(x, y, inner, h), cut, "인큐베이터 내부 (절개)");
            if (c != cut) Cut = c;
            y += h + 8f;
            var playable = Player != null && Player.HasClips;
            GUI.Label(new Rect(x, y, inner, 22f), $"공정 {t.Steps.Count}단계{(playable ? " · 누르면 그 공정으로" : t.Steps.Count > 0 ? " (움직임 없음)" : "")}", small);
            y += 24f;
            if (t.Steps.Count == 0) return;
            var listH = Mathf.Max(80f, panelHeight - (y - 8f) - 150f);
            var view = new Rect(x, y, inner, listH);
            var content = new Rect(0f, 0f, inner - 18f, t.Steps.Count * (h + 2f));
            stepScroll = GUI.BeginScrollView(view, stepScroll, content);
            for (var i = 0; i < t.Steps.Count; i++)
            {
                var s = t.Steps[i];
                var text = $"{s.No}. {s.Name}";
                var on = playable ? i == Player!.Step : i == step;
                if (GUI.Button(new Rect(0f, i * (h + 2f), content.width, h), text, on ? stepSelected! : stepButton!))
                {
                    step = i;
                    if (playable) Player!.Seek(i, 0f);
                }
            }
            GUI.EndScrollView();
            y += listH + 6f;
            if (!playable && step >= 0 && step < t.Steps.Count)   // 재생기가 있으면 설명은 재생 막대에
            {
                var s = t.Steps[step];
                var desc = $"{s.Name}\n{s.What}{(s.Where.Length > 0 ? " — " + s.Where : "")}{(s.Duration > 0 ? $"\n원본 재생 {s.Duration:F1}초" : "")}";
                GUI.Label(new Rect(x, y, inner, panelHeight - (y - 8f)), desc, small);
            }
        }

        void InfoPanel(DtInfo info, float height)
        {
            const float w = 460f;
            var text = info.Name + (info.Source.Length > 0 ? "\n출처: " + info.Source : "") + (info.Note.Length > 0 ? "\n" + info.Note : "");
            var hh = Mathf.Min(220f, small!.CalcHeight(new GUIContent(text), w - 16f) + 40f);
            var r = new Rect(8f, height - 34f - hh, w, hh);
            Remember(r);
            GUI.Box(r, GUIContent.none);
            GUI.Box(r, GUIContent.none);
            GUI.Label(new Rect(r.x + 8f, r.y + 6f, w - 16f, hh - 34f), text, small);
            if (Button(new Rect(r.xMax - 64f, r.yMax - 28f, 56f, 22f), "닫기")) Picked = null;
        }

        bool Toggle(Rect r, bool value, string text)
        {
            Remember(r);
            return GUI.Toggle(r, value, " " + text);
        }

        bool Button(Rect r, string text, bool on = false)
        {
            Remember(r);
            return GUI.Button(r, text, on ? selected! : button!);
        }

        void Remember(Rect r) => screenRects.Add(new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale));
    }
}
