using System.Text.RegularExpressions;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>
/// Номер абзаца «(1)» в начале HTML абзаца (как его выдаёт ContentRenderer: &lt;p&gt;(1) … или &lt;div class="gp-p"&gt;(1) …).
/// Страница нормы выносит его отдельно: на компьютере — на левое поле, как в печатных комментариях; на телефоне —
/// в начале текста (D12, docs/design-brief.md, раздел 7).
/// </summary>
public static partial class ParagraphNumber
{
    /// <summary>
    /// Номер «(n)» и HTML без него; номер берётся, только если это номер этого абзаца (<paramref name="subsection"/>)
    /// и он стоит в самом начале текста. Иначе — (null, исходный HTML).
    /// </summary>
    public static (string? Number, string Html) Split(string html, string? subsection)
    {
        if (string.IsNullOrEmpty(subsection)) return (null, html);
        var m = StartRegex().Match(html);
        if (!m.Success || m.Groups["n"].Value != subsection) return (null, html);
        return ($"({subsection})", m.Groups["open"].Value + html[(m.Index + m.Length)..]);
    }

    [GeneratedRegex(@"^\s*(?<open><p>|<div class=""gp-p"">)\s*\((?<n>[0-9]+[a-z]*)\)\s*")]
    private static partial Regex StartRegex();
}
