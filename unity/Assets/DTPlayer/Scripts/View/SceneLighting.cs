#nullable enable
using DTPlayer.Core.View;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DTPlayer.App.View
{
    /// <summary>
    /// 조명 (LEGOBuilder 에서 이식): 방향광(해) + 반구광(하늘 · 지평선 · 바닥 환경광) + 배경색.
    /// 프리셋(낮 · 스튜디오 · 저녁, Core 의 LightingPreset) 위에 해 방향 · 높이 · 세기를 덧붙여 조절.
    /// 그림자 품질 단계는 URP 설정의 복사본을 고쳐서 적용 (에셋 파일은 건드리지 않음).
    /// </summary>
    public static class SceneLighting
    {
        static Light? sun;
        static Camera? camera;
        static UniversalRenderPipelineAsset? runtimeAsset;

        public static Color Background { get; private set; } = new Color(0.84f, 0.87f, 0.91f);

        public static void Setup(Camera cam)
        {
            camera = cam;
            sun = FindSun() ?? CreateSun();
            cam.clearFlags = CameraClearFlags.SolidColor;
            // 템플릿 볼륨의 후처리(비네트 · 톤매핑)는 설비 색을 어둡고 탁하게 만들어 끔. 계단 현상은 URP 설정의 MSAA 로
            if (cam.TryGetComponent<UniversalAdditionalCameraData>(out var urp)) urp.renderPostProcessing = false;
            Apply(LightingPreset.Twin, 0f, null, 1f);
        }

        /// <summary>프리셋 적용. yawOffset = 해를 수평으로 돌린 각, pitch = 해 높이 (null = 프리셋 값), intensity = 세기 배율</summary>
        public static void Apply(LightingPreset p, float yawOffset, float? pitch, float intensity)
        {
            if (sun == null) return;
            sun.transform.rotation = Quaternion.Euler(pitch ?? p.SunPitch, p.SunYaw + yawOffset, 0f);
            sun.color = ToColor(p.SunColor);
            sun.intensity = p.SunIntensity * intensity;
            sun.shadowStrength = p.ShadowStrength;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ToColor(p.Sky);
            RenderSettings.ambientEquatorColor = ToColor(p.Equator);
            RenderSettings.ambientGroundColor = ToColor(p.Ground);
            Background = ToColor(p.Background);
            if (camera != null) camera.backgroundColor = Background;
        }

        /// <summary>배경색만 바꿈 (탭마다 HTML 의 scene.background)</summary>
        public static void SetBackground(Color c)
        {
            Background = c;
            if (camera != null) camera.backgroundColor = c;
        }

        /// <summary>그림자 품질: 끔 · 낮음(하드 1024 · 캐스케이드 1) · 보통(소프트 2048 · 2) · 높음(소프트 4096 · 4)</summary>
        public static void SetShadows(ShadowLevel quality)
        {
            if (sun == null) return;
            var s = ShadowSettings.For(quality);
            sun.shadows = !s.Enabled ? LightShadows.None : s.Soft ? LightShadows.Soft : LightShadows.Hard;
            if (!s.Enabled) return;
            if (runtimeAsset == null && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset current)
            {
                runtimeAsset = Object.Instantiate(current);
                runtimeAsset.name = current.name + " (runtime)";
                QualitySettings.renderPipeline = runtimeAsset;
            }
            if (runtimeAsset == null) return;
            runtimeAsset.mainLightShadowmapResolution = s.Resolution;
            runtimeAsset.shadowCascadeCount = s.Cascades;
            runtimeAsset.shadowDistance = s.Distance;
        }

        /// <summary>기기에 맞는 기본 그림자: 모바일 낮음, PC 높음</summary>
        public static ShadowLevel DefaultShadows => Application.isMobilePlatform ? ShadowLevel.Low : ShadowLevel.High;

        static Color ToColor(Rgb c) => new Color(c.R, c.G, c.B);

        static Light? FindSun()
        {
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Directional) return l;
            return null;
        }

        static Light CreateSun()
        {
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            return light;
        }
    }
}
