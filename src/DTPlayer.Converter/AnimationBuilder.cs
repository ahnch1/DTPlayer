using System.Text.Json;
using DTPlayer.Core.Scene;

namespace DTPlayer.Converter;

/// <summary>
/// 공정 표본 (바뀐 노드만, three 좌표) → 공정별 클립 (Unity 좌표, 줄인 키프레임).
///   1) 표본을 처음부터 다시 따라가며 노드 · 채널별로 바뀌는지 찾고
///   2) 바뀌는 노드는 모든 클립에서 표본마다 값을 모아 채널별로 줄임 (위치 · 크기 · 회전 = 직선 근사, 보임 · 재질 = 바뀔 때만)
/// </summary>
public static class AnimationBuilder
{
    public const float PositionTolerance = 0.0002f;   // m (0.2 mm)
    public const float ScaleTolerance = 0.0005f;
    public const float RotationTolerance = 0.0005f;   // 쿼터니언 성분 (≈ 0.06°)

    [Flags]
    enum Ch { None = 0, Pos = 1, Rot = 2, Scale = 4, Vis = 8, Mat = 16 }

    sealed class State
    {
        public double[] P = new double[3], Q = { 0, 0, 0, 1 }, S = { 1, 1, 1 };
        public bool Vis = true;
        public int[]? Mats;
        public State Clone() => new() { P = (double[])P.Clone(), Q = (double[])Q.Clone(), S = (double[])S.Clone(), Vis = Vis, Mats = Mats };
    }

    /// <param name="mapMaterials">노드 · 원본 재질 배열 → 서브메시별 재질 번호 (정점 색 노드 등 재질 채널을 못 쓰면 null)</param>
    public static List<DtClip> Build(RawAnim anim, IReadOnlyList<RawNode> nodes, Func<int, int[], int[]?> mapMaterials)
    {
        var base0 = new Dictionary<int, State>();
        State Base(int id)
        {
            if (base0.TryGetValue(id, out var s)) return s;
            var n = nodes[id];
            s = new State { Vis = !n.Hidden, Mats = n.Mat };
            if (n.P is { Length: 3 }) s.P = (double[])n.P.Clone();
            if (n.Q is { Length: 4 }) s.Q = (double[])n.Q.Clone();
            if (n.S is { Length: 3 }) s.S = (double[])n.S.Clone();
            return base0[id] = s;
        }

        // 1) 어떤 노드의 어떤 채널이 바뀌는지
        var flags = new Dictionary<int, Ch>();
        var cur = new Dictionary<int, State>();
        foreach (var clip in anim.Clips)
            foreach (var f in clip.Frames)
                foreach (var c in f.C)
                {
                    var id = c[0].GetInt32();
                    if (id < 0 || id >= nodes.Count) continue;
                    var old = cur.TryGetValue(id, out var o) ? o : Base(id);
                    var now = Parse(c, old);
                    var ch = Diff(old, now);
                    if (ch != Ch.None) flags[id] = (flags.TryGetValue(id, out var x) ? x : Ch.None) | ch;
                    cur[id] = now;
                }

        // 2) 클립마다 표본 값 모으기 → 줄이기
        var animated = flags.Keys.OrderBy(i => i).ToList();
        cur.Clear();
        var clips = new List<DtClip>();
        foreach (var clip in anim.Clips)
        {
            var times = new List<float>();
            var series = animated.ToDictionary(id => id, _ => new List<State>());
            foreach (var f in clip.Frames)
            {
                foreach (var c in f.C)
                {
                    var id = c[0].GetInt32();
                    if (id < 0 || id >= nodes.Count) continue;
                    cur[id] = Parse(c, cur.TryGetValue(id, out var o) ? o : Base(id));
                }
                times.Add((float)f.T);
                foreach (var id in animated) series[id].Add(cur.TryGetValue(id, out var s) ? s : Base(id));
            }
            var dc = new DtClip { Duration = (float)clip.Dur };
            if (times.Count > 0)
                foreach (var id in animated) dc.Tracks.Add(Track(id, flags[id], times, series[id], mapMaterials));
            clips.Add(dc);
        }
        return clips;
    }

    static State Parse(JsonElement[] c, State prev)
    {
        var s = prev.Clone();
        double D(int i) => c[i].GetDouble();
        s.P = new[] { D(1), D(2), D(3) };
        s.Q = new[] { D(4), D(5), D(6), D(7) };
        s.S = new[] { D(8), D(9), D(10) };
        s.Vis = D(11) != 0;
        if (c.Length > 12 && c[12].ValueKind == JsonValueKind.Array) s.Mats = c[12].EnumerateArray().Select(e => e.GetInt32()).ToArray();
        return s;
    }

    static Ch Diff(State a, State b)
    {
        var ch = Ch.None;
        if (!a.P.SequenceEqual(b.P)) ch |= Ch.Pos;
        if (!a.Q.SequenceEqual(b.Q)) ch |= Ch.Rot;
        if (!a.S.SequenceEqual(b.S)) ch |= Ch.Scale;
        if (a.Vis != b.Vis) ch |= Ch.Vis;
        if (!(a.Mats ?? Array.Empty<int>()).SequenceEqual(b.Mats ?? Array.Empty<int>())) ch |= Ch.Mat;
        return ch;
    }

    static DtTrack Track(int id, Ch ch, List<float> times, List<State> values, Func<int, int[], int[]?> mapMaterials)
    {
        var t = new DtTrack { Node = id };
        if (ch.HasFlag(Ch.Pos))
            (t.PositionTimes, t.Positions) = Linear(times, values.SelectMany(s => ThreeAxes.Position(s.P[0], s.P[1], s.P[2])).ToArray(), 3, PositionTolerance, false);
        if (ch.HasFlag(Ch.Rot))
            (t.RotationTimes, t.Rotations) = Linear(times, values.SelectMany(s => ThreeAxes.Rotation(s.Q[0], s.Q[1], s.Q[2], s.Q[3])).ToArray(), 4, RotationTolerance, true);
        if (ch.HasFlag(Ch.Scale))
            (t.ScaleTimes, t.Scales) = Linear(times, values.SelectMany(s => s.S.Select(v => (float)v)).ToArray(), 3, ScaleTolerance, false);
        if (ch.HasFlag(Ch.Vis))
        {
            var vis = values.Select(s => s.Vis).ToList();
            var k = Keyframes.Changes(vis);
            t.VisibleTimes = k.Select(i => times[i]).ToArray();
            t.Visible = k.Select(i => vis[i]).ToArray();
        }
        if (ch.HasFlag(Ch.Mat))
        {
            var mats = values.Select(s => s.Mats == null ? null : mapMaterials(id, s.Mats)).ToList();
            if (mats.All(m => m != null))
            {
                var k = Keyframes.Changes(mats!, ArrayComparer.Instance);
                t.MaterialTimes = k.Select(i => times[i]).ToArray();
                t.Materials = k.Select(i => mats[i]!).ToArray();
            }
        }
        return t;
    }

    static (float[] Times, float[] Values) Linear(List<float> times, float[] values, int stride, float tol, bool rotation)
    {
        var kept = Keyframes.Reduce(times, values, stride, tol, rotation);
        var v = new float[kept.Count * stride];
        for (var i = 0; i < kept.Count; i++) Array.Copy(values, kept[i] * stride, v, i * stride, stride);
        return (kept.Select(i => times[i]).ToArray(), v);
    }

    sealed class ArrayComparer : IEqualityComparer<int[]>
    {
        public static readonly ArrayComparer Instance = new();
        public bool Equals(int[]? a, int[]? b) => ReferenceEquals(a, b) || a != null && b != null && a.SequenceEqual(b);
        public int GetHashCode(int[] a) => a.Aggregate(17, (h, v) => h * 31 + v);
    }
}
