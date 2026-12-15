namespace DTPlayer.Core.Scene;

/// <summary>
/// 키프레임 줄이기 · 값 구하기 (변환기와 Unity 재생기가 같이 씀).
///   값 배열 = 키마다 stride 개 (위치 · 크기 3, 회전 4). 회전은 정규화 직선 보간(nlerp, 짧은 쪽) — 표본이 촘촘해 구면 보간과 차이 없음.
/// </summary>
public static class Keyframes
{
    public const int MaxSpan = 240;

    /// <summary>
    /// 직선 보간으로 되살렸을 때 모든 표본이 tolerance 안이면 가운데 키를 버림. 처음 · 끝 키는 항상 남김. 남긴 표본 번호를 돌려줌
    /// </summary>
    public static List<int> Reduce(IReadOnlyList<float> times, IReadOnlyList<float> values, int stride, float tolerance, bool rotation = false)
    {
        var n = times.Count;
        var kept = new List<int>();
        if (n == 0) return kept;
        kept.Add(0);
        var anchor = 0;
        var buf = new float[stride];
        for (var j = 2; j < n; j++)
        {
            if (j - anchor > MaxSpan)   // 한 구간 표본 수 상한 (검사 비용 O(구간²) 을 묶음, 키가 조금 늘 뿐)
            {
                anchor = j - 1;
                kept.Add(anchor);
                continue;
            }
            // anchor → j 한 구간으로 anchor+1 … j−1 을 다 덮을 수 있는지
            var ok = true;
            for (var m = anchor + 1; m < j && ok; m++)
            {
                var span = times[j] - times[anchor];
                var u = span > 0f ? (times[m] - times[anchor]) / span : 0f;
                Lerp(values, anchor * stride, j * stride, stride, u, rotation, buf);
                for (var c = 0; c < stride; c++)
                    if (MathF.Abs(buf[c] - values[m * stride + c]) > tolerance && !(rotation && SameRotationFlipped(buf, values, m * stride, tolerance))) { ok = false; break; }
            }
            if (!ok)
            {
                anchor = j - 1;
                kept.Add(anchor);
            }
        }
        if (n > 1) kept.Add(n - 1);
        return kept;
    }

    static bool SameRotationFlipped(float[] q, IReadOnlyList<float> values, int at, float tol)
    {
        for (var c = 0; c < 4; c++) if (MathF.Abs(q[c] + values[at + c]) > tol) return false;
        return true;
    }

    /// <summary>값이 바뀌는 키만 남김 (보임 · 재질처럼 유지하는 채널). 처음 키는 항상</summary>
    public static List<int> Changes<T>(IReadOnlyList<T> values, IEqualityComparer<T>? eq = null)
    {
        eq ??= EqualityComparer<T>.Default;
        var kept = new List<int>();
        for (var i = 0; i < values.Count; i++)
            if (i == 0 || !eq.Equals(values[i], values[i - 1])) kept.Add(i);
        return kept;
    }

    /// <summary>시각 t 의 값 (직선 · nlerp). t 가 범위 밖이면 끝 값</summary>
    public static void Sample(float[] times, float[] values, int stride, float t, bool rotation, float[] result)
    {
        var (a, b, u) = Locate(times, t);
        Lerp(values, a * stride, b * stride, stride, u, rotation, result);
    }

    /// <summary>유지 채널: t 이하의 마지막 키 번호</summary>
    public static int Hold(float[] times, float t)
    {
        var (a, b, u) = Locate(times, t);
        return u >= 1f ? b : a;
    }

    /// <summary>t 를 감싸는 두 키와 그 사이 비율 (이분 탐색)</summary>
    public static (int A, int B, float U) Locate(float[] times, float t)
    {
        var n = times.Length;
        if (n == 0) return (0, 0, 0f);
        if (t <= times[0]) return (0, 0, 0f);
        if (t >= times[n - 1]) return (n - 1, n - 1, 0f);
        int lo = 0, hi = n - 1;
        while (hi - lo > 1)
        {
            var mid = (lo + hi) / 2;
            if (times[mid] <= t) lo = mid; else hi = mid;
        }
        var span = times[hi] - times[lo];
        return (lo, hi, span > 0f ? (t - times[lo]) / span : 1f);
    }

    static void Lerp(IReadOnlyList<float> v, int a, int b, int stride, float u, bool rotation, float[] r)
    {
        var sign = 1f;
        if (rotation)
        {
            var dot = 0f;
            for (var c = 0; c < stride; c++) dot += v[a + c] * v[b + c];
            if (dot < 0f) sign = -1f;
        }
        for (var c = 0; c < stride; c++) r[c] = v[a + c] + (v[b + c] * sign - v[a + c]) * u;
        if (!rotation) return;
        var len = 0f;
        for (var c = 0; c < stride; c++) len += r[c] * r[c];
        len = MathF.Sqrt(len);
        if (len > 1e-8f) for (var c = 0; c < stride; c++) r[c] /= len;
    }
}
