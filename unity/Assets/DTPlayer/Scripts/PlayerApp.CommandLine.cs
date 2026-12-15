#nullable enable
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using DTPlayer.App.View;
using DTPlayer.Core.View;
using UnityEngine;

namespace DTPlayer.App
{
    /// <summary>
    /// 명령줄 (확인 · 자동 테스트용):
    ///   -dtScene 파일.dtscene.json, -dtTab 키|번호 (u1 · sa · asm … 또는 0부터), -dtView HTML시점 (iso · front · rear · side · top · deck · gantry · portL · portR · amr · store),
    ///   -dtPreset iso|front|back|left|right|top|bottom (공통 시점), -dtOrtho, -dtLabels ess|size|other|all, -dtCode (코드명), -dtCut (절개),
    ///   -dtStep 공정번호(0부터) · -dtProgress 0~1 (그 공정의 진행률) · -dtSpeed 배속 · -dtPlay (재생 시작),
    ///   -dtClick x,y (그 화면 좌표 클릭, 아래가 0), -dtCapture 파일.png (UI 없는 스크린샷), -dtShot 파일.png (UI 포함 스크린샷 찍고 종료)
    /// </summary>
    public sealed partial class PlayerApp
    {
        static string? Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        static bool Flag(string name) => Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));

        void ApplyCommandLine()
        {
            if (scene == null || rig == null || hud == null || labels == null) return;
            if (Arg("-dtTab") is { } tab)
            {
                var i = scene.Tabs.FindIndex(t => string.Equals(t.Key, tab, StringComparison.OrdinalIgnoreCase));
                if (i < 0 && int.TryParse(tab, out var n)) i = n;
                if (i >= 0 && i < scene.Tabs.Count) ShowTab(i); else Debug.LogWarning($"-dtTab: 없는 탭 {tab}");
            }
            if (Arg("-dtView") is { } view) ShowView(view);
            if (Arg("-dtPreset") is { } preset)
            {
                if (Enum.TryParse<ViewPreset>(preset, true, out var p)) { rig.SetPreset(p); rig.Fit(); }
                else Debug.LogWarning($"-dtPreset: 모르는 시점 {preset}");
            }
            if (Flag("-dtOrtho")) rig.ToggleProjection();
            if (Arg("-dtLabels") is { } lab)
            {
                labels.Essential = lab == "ess";
                labels.Size = lab is "size" or "all";
                labels.Other = lab is "other" or "all";
            }
            if (Flag("-dtCode")) labels.Code = true;
            if (Flag("-dtCut")) hud.Cut = true;
            if (player != null && player.HasClips)
            {
                var step = Arg("-dtStep") is { } st && int.TryParse(st, out var si) ? si : player.Step;
                var prog = Arg("-dtProgress") is { } pr && float.TryParse(pr, NumberStyles.Float, CultureInfo.InvariantCulture, out var pv) ? pv : 0f;
                player.Seek(step, prog * player.StepDurationOf(step));
                if (Arg("-dtSpeed") is { } sp && float.TryParse(sp, NumberStyles.Float, CultureInfo.InvariantCulture, out var spd)) player.Speed = spd;
                if (Flag("-dtPlay")) player.Playing = true;
            }
            rig.SnapToGoal();
            var click = Arg("-dtClick");
            var capture = Arg("-dtCapture");
            var shot = Arg("-dtShot");
            if (click != null || capture != null || shot != null) StartCoroutine(Scripted(click, capture, shot));
        }

        IEnumerator Scripted(string? click, string? capture, string? shot)
        {
            for (var i = 0; i < 3; i++) yield return null;   // 메시 업로드 · 그림자 한 바퀴
            if (click != null && TryPoint(click, out var p))
            {
                rig!.SnapToGoal();
                Click(p);
                yield return null;
            }
            if (capture != null)
            {
                Ui.Hidden = true;
                yield return new WaitForEndOfFrame();
                Save(ScreenCapture.CaptureScreenshotAsTexture(), capture);
                Ui.Hidden = false;
                yield return null;
            }
            if (shot != null)
            {
                for (var i = 0; i < 2; i++) yield return null;
                yield return new WaitForEndOfFrame();
                Save(ScreenCapture.CaptureScreenshotAsTexture(), shot);
                Debug.Log($"평균 프레임 {Time.smoothDeltaTime * 1000f:F1} ms");
                Application.Quit();
            }
        }

        static bool TryPoint(string s, out Vector2 p)
        {
            p = default;
            var parts = s.Split(',');
            if (parts.Length != 2 || !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) return false;
            p = new Vector2(x, y);
            return true;
        }

        static void Save(Texture2D tex, string path)
        {
            var full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllBytes(full, tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log($"스크린샷: {full}");
        }
    }
}
