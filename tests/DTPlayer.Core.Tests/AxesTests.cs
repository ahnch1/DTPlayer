using DTPlayer.Core.Scene;
using DTPlayer.Core.View;

namespace DTPlayer.Core.Tests;

public class AxesTests
{
    [Fact]
    public void Position_MirrorsZ_AndScalesToMeters()
    {
        Assert.Equal(new[] { 1f, 2f, -3f }, ThreeAxes.Position(1000, 2000, 3000));
    }

    [Fact]
    public void Rotation_MirrorAcrossZPlane()
    {
        // three: y 축 90° = (0, sin45, 0, cos45) → 거울(z 뒤집기) 후에는 반대 방향 회전
        var s = MathF.Sqrt(0.5f);
        var q = ThreeAxes.Rotation(0, s, 0, s);
        Assert.Equal(0f, q[0]);
        Assert.Equal(-s, q[1], 5);
        Assert.Equal(0f, q[2]);
        Assert.Equal(s, q[3], 5);
    }

    [Fact]
    public void TwinWorld_MapsDepthToUnityZ_AndHeightToY()
    {
        // 원본 월드 (X 가로, Y 깊이, Z 높이) = (100, −759, 2000) mm → Unity (0.1, 2, −0.759)
        Assert.Equal(new[] { 0.1f, 2f, -0.759f }, ThreeAxes.FromTwinWorld(100, -759, 2000));
        // HTML 은 three(x, y, z) = (X, Z, −Y) 로 그림 → Position 변환과 같은 점이어야 함
        Assert.Equal(ThreeAxes.FromTwinWorld(100, -759, 2000), ThreeAxes.Position(100, 2000, 759));
    }

    [Fact]
    public void FlipWinding_SwapsLastTwo()
    {
        var t = new[] { 0, 1, 2, 3, 4, 5 };
        ThreeAxes.FlipWinding(t);
        Assert.Equal(new[] { 0, 2, 1, 3, 5, 4 }, t);
    }

    [Theory]
    [InlineData(0f, 0f, -5f)]      // 정면 (−z 에서 +z 를 봄) → yaw 0
    [InlineData(5f, 0f, 0f)]       // +x 쪽에서 → yaw −90
    [InlineData(0f, 5f, -0.0001f)] // 위에서 → pitch 90 근처
    public void FromLookAt_RoundTripsOrbitFormula(float px, float py, float pz)
    {
        var target = new[] { 0f, 0f, 0f };
        var (yaw, pitch, dist) = ViewMath.FromLookAt(new[] { px, py, pz }, target);
        // 위치 = 중심 + Euler(pitch, yaw, 0) · (0, 0, −거리)
        var y = yaw * MathF.PI / 180f; var p = pitch * MathF.PI / 180f;
        var fx = MathF.Sin(y) * MathF.Cos(p); var fy = -MathF.Sin(p); var fz = MathF.Cos(y) * MathF.Cos(p);
        Assert.Equal(px, -fx * dist, 3);
        Assert.Equal(py, -fy * dist, 3);
        Assert.Equal(pz, -fz * dist, 3);
    }
}
