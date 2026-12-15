using System.Reflection;
using System.Text.RegularExpressions;

namespace DTPlayer.Converter;

/// <summary>
/// HTML 트윈 원본 → 변환용 하네스 HTML.
///   1) three.js 스크립트 바로 뒤에 prehook.js (THREE.Scene 기록, 대비책)
///   2) 탭 스크립트의 "let cam, renderer, controls" 앞에 window.__DT__ = { TABS, U, USUB, asmU, asmS } (탭 이름 · 시점 · 라벨 · 공정)
/// 원본 파일은 바꾸지 않는다.
/// </summary>
public static class TwinHtml
{
    static readonly Regex TabHook = new(@"(\r?\n)([ \t]*)let cam, renderer, controls", RegexOptions.Compiled);
    const string ExposeTabs =
        "G.__DT__ = { TABS: typeof TABS !== \"undefined\" ? TABS : null, U: typeof U !== \"undefined\" ? U : null, " +
        "USUB: typeof USUB !== \"undefined\" ? USUB : null, asmU: typeof asmU !== \"undefined\" ? asmU : null, asmS: typeof asmS !== \"undefined\" ? asmS : null };";

    public sealed record Harness(string Html, bool TabsHooked, bool SceneHooked);

    public static Harness Build(string html)
    {
        var sceneHooked = false;
        var threeEnd = FindThreeScriptEnd(html);
        if (threeEnd >= 0)
        {
            html = html.Insert(threeEnd, "\n<script>" + Resource("prehook.js") + "</script>");
            sceneHooked = true;
        }
        var tabsHooked = false;
        var m = TabHook.Match(html);
        if (m.Success)
        {
            html = html.Substring(0, m.Index) + m.Groups[1].Value + m.Groups[2].Value + ExposeTabs + html.Substring(m.Index);
            tabsHooked = true;
        }
        return new Harness(html, tabsHooked, sceneHooked);
    }

    /// <summary>three.js 를 정의하는 인라인 스크립트의 &lt;/script&gt; 뒤 위치 (없으면 −1)</summary>
    internal static int FindThreeScriptEnd(string html)
    {
        var at = html.IndexOf("Three.js Authors", StringComparison.Ordinal);
        if (at < 0) at = html.IndexOf(".THREE={}", StringComparison.Ordinal);
        if (at < 0) return -1;
        var end = html.IndexOf("</script>", at, StringComparison.OrdinalIgnoreCase);
        return end < 0 ? -1 : end + "</script>".Length;
    }

    /// <summary>문서 제목 (&lt;title&gt;)</summary>
    public static string Title(string html)
    {
        var m = Regex.Match(html, @"<title>(.*?)</title>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        return m.Success ? System.Net.WebUtility.HtmlDecode(m.Groups[1].Value.Trim()) : "";
    }

    public static string Resource(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("DTPlayer.Converter.Js." + name)
            ?? throw new InvalidOperationException($"내장 스크립트 없음: {name}");
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}
