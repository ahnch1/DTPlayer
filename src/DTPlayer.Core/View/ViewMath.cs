namespace DTPlayer.Core.View;

/// <summary>시점 프리셋 (계획서 5장)</summary>
public enum ViewPreset { Iso, Front, Back, Left, Right, Top, Bottom }

/// <summary>
/// 궤도(Orbit) 카메라 계산. 카메라 위치 = 중심 + Rotation(pitch, yaw) · (0, 0, −거리) — Unity Quaternion.Euler(pitch, yaw, 0) 기준.
///   yaw 0 = 정면(−z 쪽에서 +z 를 봄), yaw 90 = 왼쪽(−x 쪽), pitch 90 = 위에서 내려다봄
/// </summary>
public static class ViewMath
{
    public const float MinPitch = -90f, MaxPitch = 90f;

    /// <summary>등각(ISO) 시점의 내려다보는 각: atan(1/√2) ≈ 35.26°</summary>
    public const float IsoPitch = 35.2644f;

    public static (float Yaw, float Pitch) Angles(ViewPreset preset) => preset switch
    {
        ViewPreset.Front => (0f, 0f),
        ViewPreset.Back => (180f, 0f),
        ViewPreset.Left => (90f, 0f),
        ViewPreset.Right => (-90f, 0f),
        ViewPreset.Top => (0f, 90f),
        ViewPreset.Bottom => (0f, -90f),
        _ => (-45f, IsoPitch),
    };

    /// <summary>프리셋 이름 (화면 버튼)</summary>
    public static string Label(ViewPreset preset) => preset switch
    {
        ViewPreset.Front => "정면",
        ViewPreset.Back => "후면",
        ViewPreset.Left => "좌측",
        ViewPreset.Right => "우측",
        ViewPreset.Top => "상면",
        ViewPreset.Bottom => "하면",
        _ => "등각",
    };

    public static float ClampPitch(float pitch) => Math.Clamp(pitch, MinPitch, MaxPitch);

    /// <summary>yaw 를 (−180, 180] 로</summary>
    public static float WrapYaw(float yaw)
    {
        yaw %= 360f;
        if (yaw > 180f) yaw -= 360f;
        if (yaw <= -180f) yaw += 360f;
        return yaw;
    }

    /// <summary>from → to 의 가장 짧은 각도 차이 (부드러운 전환용)</summary>
    public static float DeltaYaw(float from, float to) => WrapYaw(to - from);

    /// <summary>원근: 반지름 radius 인 구가 화면에 다 들어오는 거리 (세로 시야각 · 화면 비율, 여백 margin 배)</summary>
    public static float FitDistance(float radius, float verticalFovDeg, float aspect, float margin = 1.1f)
    {
        var vHalf = verticalFovDeg * 0.5f * MathF.PI / 180f;
        var hHalf = MathF.Atan(MathF.Tan(vHalf) * aspect);
        var half = MathF.Min(vHalf, hHalf);
        return MathF.Max(radius, 0.5f) * margin / MathF.Sin(half);
    }

    /// <summary>직교: 반지름 radius 가 다 들어오는 orthographicSize (화면 세로의 절반)</summary>
    public static float FitOrthoSize(float radius, float aspect, float margin = 1.1f)
    {
        var r = MathF.Max(radius, 0.5f) * margin;
        return aspect >= 1f ? r : r / aspect;
    }

    /// <summary>
    /// 카메라 위치 · 바라보는 점 (Unity 좌표) → 궤도 (yaw, pitch, 거리). 위치 = 중심 + Euler(pitch, yaw, 0) · (0, 0, −거리) 를 거꾸로 푼 것.
    /// </summary>
    public static (float Yaw, float Pitch, float Distance) FromLookAt(float[] position, float[] target)
    {
        var dx = position[0] - target[0];
        var dy = position[1] - target[1];
        var dz = position[2] - target[2];
        var dist = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        if (dist < 1e-6f) return (0f, 0f, 0f);
        // 카메라 → 중심 방향 f = −d/|d|. Euler(pitch, yaw) 의 앞 방향 = (sin yaw · cos pitch, −sin pitch, cos yaw · cos pitch)
        var fx = -dx / dist; var fy = -dy / dist; var fz = -dz / dist;
        var pitch = MathF.Asin(Math.Clamp(-fy, -1f, 1f)) * 180f / MathF.PI;
        var yaw = MathF.Abs(fx) < 1e-6f && MathF.Abs(fz) < 1e-6f ? 0f : MathF.Atan2(fx, fz) * 180f / MathF.PI;
        return (yaw, ClampPitch(pitch), dist);
    }

    /// <summary>원근 거리와 같은 크기로 보이는 직교 크기 (투영 전환 시 크기 유지)</summary>
    public static float OrthoSizeForDistance(float distance, float verticalFovDeg) =>
        distance * MathF.Tan(verticalFovDeg * 0.5f * MathF.PI / 180f);
}
