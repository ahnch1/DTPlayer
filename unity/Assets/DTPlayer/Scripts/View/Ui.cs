using UnityEngine;

namespace DTPlayer.App.View
{
    /// <summary>화면 UI 공통: Hidden = 스크린샷 프레임 (UI 숨김), Scale = 고해상도 화면 배율 (IMGUI)</summary>
    public static class Ui
    {
        public static bool Hidden { get; set; }

        public static float Scale => Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
    }
}
