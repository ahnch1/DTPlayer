#nullable enable
using System;
using System.Collections.Generic;
using DTPlayer.Core.Scene;
using UnityEngine;

namespace DTPlayer.App.View
{
    /// <summary>
    /// 화면 라벨 (HTML 트윈의 오버레이 라벨과 같음): 3D 위치를 화면에 투영해 글상자로. 분류별로 켬 — 필수 · 크기 · 기타, 코드명 표기.
    /// 겹치면 위로 쌓음 (최대 6번, HTML 의 declutter 와 같은 규칙).
    /// </summary>
    public sealed class LabelOverlay : MonoBehaviour
    {
        public bool Essential, Size, Other, Code;
        public bool AnyOn => Essential || Size || Other;

        Camera cam = null!;
        Func<IReadOnlyList<DtLabel>> labels = () => Array.Empty<DtLabel>();
        GUIStyle? style;
        readonly List<Rect> placed = new List<Rect>();
        readonly List<(DtLabel Label, Vector2 Pos, int Priority)> visible = new List<(DtLabel, Vector2, int)>();

        public void Init(Camera cam, Func<IReadOnlyList<DtLabel>> labels) => (this.cam, this.labels) = (cam, labels);

        /// <summary>HTML 과 같은 규칙: 필수를 켜면 필수 라벨만, 아니면 크기 · 기타 따로</summary>
        bool Shown(DtLabel l) => Essential ? l.Essential : l.Kind == "size" ? Size : Other;

        void OnGUI()
        {
            if (cam == null || !AnyOn || Ui.Hidden || Event.current.type != EventType.Repaint) return;
            var scale = Ui.Scale;
            style ??= new GUIStyle(GUI.skin.box) { fontSize = 11, wordWrap = false, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(5, 5, 2, 2) };
            visible.Clear();
            foreach (var l in labels())
            {
                if (!Shown(l)) continue;
                var sp = cam.WorldToScreenPoint(new Vector3(l.Position[0], l.Position[1], l.Position[2]));
                if (sp.z <= 0f) continue;
                visible.Add((l, new Vector2(sp.x / scale, (Screen.height - sp.y) / scale), l.Essential ? 0 : l.Kind == "size" ? 2 : 1));
            }
            visible.Sort((a, b) => a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : a.Pos.y.CompareTo(b.Pos.y));
            placed.Clear();
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            foreach (var (l, p, _) in visible)
            {
                var text = Code && !string.IsNullOrEmpty(l.Code) ? l.Code! : l.Text;
                var content = new GUIContent(text);
                var size = style.CalcSize(content);
                var r = new Rect(p.x - size.x / 2f, p.y - size.y, size.x, size.y);
                for (var k = 0; k < 6; k++)
                {
                    var hit = placed.Find(o => o.Overlaps(r));
                    if (hit == default) break;
                    r.y = hit.y - r.height - 2f;
                }
                if (r.y < 0f) r.y = p.y - size.y;
                placed.Add(r);
                var prev = GUI.backgroundColor;
                GUI.backgroundColor = StyleColor(l.Style);
                style.normal.textColor = TextColor(l.Style);
                GUI.Box(r, content, style);
                GUI.backgroundColor = prev;
            }
            GUI.matrix = old;
        }

        static Color StyleColor(string? s) => s switch
        {
            "red" => new Color(1f, 0.85f, 0.85f),
            "org" => new Color(1f, 0.9f, 0.8f),
            "blue" => new Color(0.85f, 0.92f, 1f),
            "green" => new Color(0.86f, 0.96f, 0.86f),
            "navy" => new Color(0.86f, 0.89f, 0.96f),
            _ => new Color(1f, 1f, 1f, 0.95f),
        };

        static Color TextColor(string? s) => s switch
        {
            "red" => new Color(0.72f, 0.11f, 0.11f),
            "org" => new Color(0.8f, 0.35f, 0.05f),
            "blue" => new Color(0.08f, 0.4f, 0.75f),
            "green" => new Color(0.18f, 0.49f, 0.2f),
            "navy" => new Color(0.12f, 0.23f, 0.37f),
            _ => new Color(0.15f, 0.2f, 0.25f),
        };
    }
}
