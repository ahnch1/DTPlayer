using System.Globalization;

namespace DTPlayer.Core.View;

/// <summary>색 (0~1 선형이 아니라 화면 sRGB 값)</summary>
public readonly record struct Rgb(float R, float G, float B)
{
    public static Rgb Hex(string hex)
    {
        var v = uint.Parse(hex.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Rgb(((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
    }
}

/// <summary>
/// 조명 프리셋 (계획서 5장): 해(방향광) 각도 · 세기 · 색 + 반구광(하늘 · 지평선 · 바닥) + 배경색.
/// SunYaw: 위에서 보아 해가 비추는 방향 (Unity Euler y), SunPitch: 내려다보는 각 (0 = 수평, 90 = 바로 위).
/// </summary>
public sealed record LightingPreset(string Id, string Label, float SunYaw, float SunPitch, float SunIntensity,
    Rgb SunColor, Rgb Sky, Rgb Equator, Rgb Ground, Rgb Background, float ShadowStrength)
{
    /// <summary>트윈: HTML 트윈과 같은 느낌 (반구광 흰 하늘 · 회청 바닥 + 왼쪽 앞 위의 해, 배경 #F5F7FA)</summary>
    public static readonly LightingPreset Twin = new("twin", "트윈", 143f, 47f, 1.1f,
        Rgb.Hex("#FFFFFF"), Rgb.Hex("#E6E9EE"), Rgb.Hex("#C3CAD3"), Rgb.Hex("#8899AA"), Rgb.Hex("#F5F7FA"), 0.5f);

    public static readonly LightingPreset Day = new("day", "낮", -35f, 50f, 1.25f,
        Rgb.Hex("#FFF8EB"), Rgb.Hex("#B3BFD6"), Rgb.Hex("#949494"), Rgb.Hex("#5C5752"), Rgb.Hex("#D6DEE8"), 0.75f);

    /// <summary>스튜디오: 위에서 고르게, 그림자 옅게, 흰 배경 (설명서 · 제품 사진 느낌)</summary>
    public static readonly LightingPreset Studio = new("studio", "스튜디오", -20f, 70f, 1.0f,
        Rgb.Hex("#FFFFFF"), Rgb.Hex("#D9D9DE"), Rgb.Hex("#BFBFC4"), Rgb.Hex("#8C8C91"), Rgb.Hex("#F2F2F2"), 0.45f);

    /// <summary>저녁: 낮은 해, 주황빛, 긴 그림자, 어두운 하늘</summary>
    public static readonly LightingPreset Evening = new("evening", "저녁", 60f, 14f, 1.1f,
        Rgb.Hex("#FFB070"), Rgb.Hex("#5A6A94"), Rgb.Hex("#8A6A5A"), Rgb.Hex("#3A3030"), Rgb.Hex("#3C4766"), 0.85f);

    public static IReadOnlyList<LightingPreset> All { get; } = new[] { Twin, Day, Studio, Evening };

    public static LightingPreset? Find(string id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
}

/// <summary>그림자 품질 단계 (계획서 5장 · 7장: PC 는 캐스케이드 2~4, 모바일은 1 · 1024 · 하드)</summary>
public enum ShadowLevel { Off, Low, Medium, High }

public readonly record struct ShadowSettings(bool Enabled, bool Soft, int Resolution, int Cascades, float Distance)
{
    public static ShadowSettings For(ShadowLevel q) => q switch
    {
        ShadowLevel.Off => new(false, false, 1024, 1, 0f),
        ShadowLevel.Low => new(true, false, 1024, 1, 40f),
        ShadowLevel.Medium => new(true, true, 2048, 2, 60f),
        _ => new(true, true, 4096, 4, 80f),
    };

    public static string Label(ShadowLevel q) => q switch
    {
        ShadowLevel.Off => "끔",
        ShadowLevel.Low => "낮음",
        ShadowLevel.Medium => "보통",
        _ => "높음",
    };
}

/// <summary>스크린샷 파일 이름: DTPlayer_모델이름_20261214_153012.png (파일 이름에 못 쓰는 글자는 _)</summary>
public static class ScreenshotName
{
    public static string For(string modelName, DateTime time)
    {
        var bad = new HashSet<char>(Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?* "));
        var name = new string(modelName.Trim().Select(c => bad.Contains(c) || c < 32 ? '_' : c).ToArray()).Trim('_', '.');
        if (name.Length > 40) name = name.Substring(0, 40);
        var prefix = name.Length > 0 ? $"{AppInfo.Name}_{name}" : AppInfo.Name;
        return $"{prefix}_{time:yyyyMMdd_HHmmss}.png";
    }
}
