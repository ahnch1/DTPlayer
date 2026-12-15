#nullable enable
using UnityEngine;

namespace DTPlayer.App.View
{
    /// <summary>
    /// 창 설정 (LEGOBuilder 에서 이식, PlayerPrefs): 기본은 창 모드 · 가장자리를 끌어 크기 조절 (Player 설정 resizableWindow). F11 = 전체 화면 ↔ 창.
    /// </summary>
    public static class AppSettings
    {
        const string FullscreenKey = "dt.fullscreen";

        public static readonly Vector2Int DefaultWindow = new Vector2Int(1280, 800);

        public static bool HasWindow => Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.OSXPlayer or RuntimePlatform.LinuxPlayer;

        public static bool Fullscreen => Screen.fullScreenMode != FullScreenMode.Windowed;

        /// <summary>시작할 때: 전체 화면으로 저장해 둔 게 아니면 창 모드로 (명령줄 -screen-* 가 있으면 손대지 않음)</summary>
        public static void ApplyStartup(bool commandLineScreen)
        {
            if (!HasWindow || commandLineScreen) return;
            var wantFull = PlayerPrefs.GetInt(FullscreenKey, 0) != 0;
            if (wantFull == Fullscreen) return;
            if (wantFull) SetFullscreen();
            else SetWindow(Screen.width >= Display.main.systemWidth ? DefaultWindow : new Vector2Int(Screen.width, Screen.height));
        }

        public static void SetWindow(Vector2Int size)
        {
            var w = Mathf.Min(size.x, Mathf.RoundToInt(Display.main.systemWidth * 0.9f));
            var h = Mathf.Min(size.y, Mathf.RoundToInt(Display.main.systemHeight * 0.9f));
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
            Remember(false);
        }

        public static void SetFullscreen()
        {
            Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            Remember(true);
        }

        public static void ToggleFullscreen()
        {
            if (!HasWindow) return;
            if (Fullscreen) SetWindow(DefaultWindow);
            else SetFullscreen();
        }

        static void Remember(bool full)
        {
            PlayerPrefs.SetInt(FullscreenKey, full ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
