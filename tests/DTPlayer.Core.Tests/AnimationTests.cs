using DTPlayer.Converter;
using DTPlayer.Core.Scene;

namespace DTPlayer.Core.Tests;

public class AnimationTests
{
    [Fact]
    public void Reduce_DropsCollinearSamples_KeepsCorners()
    {
        // 0→1 직선 (0~1초) 뒤 1 유지 (1~2초): 꺾이는 1초 · 처음 · 끝만 남아야 함
        var times = Enumerable.Range(0, 21).Select(i => i * 0.1f).ToArray();
        var values = times.Select(t => Math.Min(1f, t)).ToArray();
        var kept = Keyframes.Reduce(times, values, 1, 1e-4f);
        Assert.Equal(new[] { 0, 10, 20 }, kept);
    }

    [Fact]
    public void Reduce_KeepsEverySampleOfACurve()
    {
        var times = Enumerable.Range(0, 11).Select(i => i * 0.1f).ToArray();
        var values = times.Select(t => t * t).ToArray();
        Assert.True(Keyframes.Reduce(times, values, 1, 1e-4f).Count > 5);
    }

    [Fact]
    public void Sample_InterpolatesAndClamps()
    {
        var times = new[] { 0f, 2f };
        var values = new[] { 0f, 0f, 0f, 2f, 4f, 6f };
        var r = new float[3];
        Keyframes.Sample(times, values, 3, 1f, false, r);
        Assert.Equal(new[] { 1f, 2f, 3f }, r);
        Keyframes.Sample(times, values, 3, 9f, false, r);
        Assert.Equal(new[] { 2f, 4f, 6f }, r);
        Assert.Equal(0, Keyframes.Hold(new[] { 0f, 1f }, 0.99f));
        Assert.Equal(1, Keyframes.Hold(new[] { 0f, 1f }, 1f));
    }

    [Fact]
    public void Sample_Rotation_TakesShortWay_AndNormalizes()
    {
        var s = MathF.Sqrt(0.5f);
        // 같은 회전의 두 부호 (q, −q): 가운데도 같은 회전이어야 함
        var values = new[] { 0f, s, 0f, s, 0f, -s, 0f, -s };
        var r = new float[4];
        Keyframes.Sample(new[] { 0f, 1f }, values, 4, 0.5f, true, r);
        Assert.Equal(1f, MathF.Abs(r[1] * s + r[3] * s), 4);
    }

    static RawAnim Anim() => RawExport.Parse("""
        { "tabs": [ { "key": "u1", "root": 0, "anim": { "rate": 2, "samples": 6, "clips": [
            { "dur": 1, "frames": [
                { "t": 0, "c": [] },
                { "t": 0.5, "c": [ [1, 500, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, [0]] ] },
                { "t": 1, "c": [ [1, 1000, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, [0]] ] } ] },
            { "dur": 1, "frames": [
                { "t": 0, "c": [ [2, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 0, [1]] ] },
                { "t": 1, "c": [ [2, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, [1]] ] } ] } ] } } ] }
        """).Tabs[0].Anim!;

    static readonly List<RawNode> Nodes = new()
    {
        new RawNode { Name = "scene", Kids = new[] { 1, 2 } },
        new RawNode { Name = "carriage", Geo = 0, Mat = new[] { 0 } },
        new RawNode { Name = "plate", Geo = 0, Mat = new[] { 0 }, Hidden = true },
    };

    [Fact]
    public void Build_TracksOnlyChangingNodesAndChannels_InEveryClip()
    {
        var clips = AnimationBuilder.Build(Anim(), Nodes, (_, m) => m);
        Assert.Equal(2, clips.Count);
        Assert.All(clips, c => Assert.Equal(new[] { 1, 2 }, c.Tracks.Select(t => t.Node)));   // 움직이는 노드는 모든 클립에

        var carriage = clips[0].Tracks[0];
        Assert.Equal(new[] { 0f, 1f }, carriage.PositionTimes);                          // 직선 → 처음 · 끝 키만
        Assert.Equal(new[] { 0f, 0f, 0f, 1f, 0f, 0f }, carriage.Positions);               // mm → m
        Assert.Null(carriage.RotationTimes);                                             // 안 바뀌는 채널은 없음
        Assert.Null(carriage.VisibleTimes);
        Assert.Equal(new[] { 1f, 0f, 0f, 1f, 0f, 0f }, clips[1].Tracks[0].Positions);     // 다음 클립은 끝난 자리에서 시작

        var plate = clips[1].Tracks[1];
        Assert.Equal(new[] { 0f, 1f }, plate.VisibleTimes);
        Assert.Equal(new[] { false, true }, plate.Visible);
        Assert.Equal(new[] { 1 }, plate.Materials![0]);
        Assert.Equal(new[] { 0 }, clips[0].Tracks[1].Materials![0]);                    // 첫 클립 = 원래 재질 · 숨김
        Assert.Equal(new[] { false }, clips[0].Tracks[1].Visible);
    }
}
