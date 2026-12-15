namespace DTPlayer.Core.Scene;

/// <summary>
/// three.js (오른손 · Y 위 · mm) → Unity (왼손 · Y 위 · m) 변환.
///   z 축을 뒤집는 거울 변환: 점 (x, y, z) → (x, y, −z) · 단위 배율, 쿼터니언 (x, y, z, w) → (−x, −y, z, w), 크기는 그대로.
///   거울이므로 삼각형 감김 방향이 바뀜 → 인덱스 순서 (a, b, c) → (a, c, b) 로 앞면 유지.
///   HTML 트윈은 three(x, y, z) = (X, Z, −Y) 로 그리므로 결과는 Unity (X, Z, Y): 정면(−Y) 은 Unity −z 쪽.
/// </summary>
public static class ThreeAxes
{
    /// <summary>mm → m</summary>
    public const double MillimetersToMeters = 0.001;

    public static float[] Position(double x, double y, double z, double scale = MillimetersToMeters) =>
        new[] { (float)(x * scale), (float)(y * scale), (float)(-z * scale) };

    public static float[] Rotation(double x, double y, double z, double w) =>
        new[] { (float)-x, (float)-y, (float)z, (float)w };

    /// <summary>방향 (법선): z 만 뒤집음, 배율 없음</summary>
    public static float[] Direction(double x, double y, double z) => new[] { (float)x, (float)y, (float)-z };

    /// <summary>xyz 이어 붙인 배열 전체를 변환 (점이면 scale, 방향이면 1)</summary>
    public static float[] Points(IReadOnlyList<double> xyz, double scale)
    {
        var r = new float[xyz.Count];
        for (var i = 0; i + 2 < xyz.Count; i += 3)
        {
            r[i] = (float)(xyz[i] * scale);
            r[i + 1] = (float)(xyz[i + 1] * scale);
            r[i + 2] = (float)(-xyz[i + 2] * scale);
        }
        return r;
    }

    /// <summary>삼각형 인덱스의 감김 방향 뒤집기 (제자리)</summary>
    public static void FlipWinding(int[] triangles)
    {
        for (var i = 0; i + 2 < triangles.Length; i += 3)
            (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
    }

    /// <summary>HTML 트윈 월드 좌표 (X 가로, Y 깊이(+Y 후면), Z 높이, mm) → Unity (m)</summary>
    public static float[] FromTwinWorld(double x, double y, double z) =>
        new[] { (float)(x * MillimetersToMeters), (float)(z * MillimetersToMeters), (float)(y * MillimetersToMeters) };
}
