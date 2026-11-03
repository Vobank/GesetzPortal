using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>
/// Делает распознанные ссылки в HTML абзаца кликабельными. HTML уже безопасен (его строит
/// <c>ContentRenderer</c> из белого списка тегов) — сюда добавляются только &lt;a href&gt;
/// с экранированным адресом.
/// <list type="bullet">
/// <item>Ссылка на одну норму ("§ 573 Abs. 2") — ссылкой становится весь текст ссылки.</item>
/// <item>Перечисление ("§§ 80a bis 82, 84") — каждый номер ведёт на свою норму.</item>
/// <item>Один и тот же текст с разными целями (например, разный закон из контекста) не связывается:
///   лучше без ссылки, чем с ложной.</item>
/// </list>
/// </summary>
public static class ReferenceLinker
{
    /// <param name="newTab">Не null — ссылки открываются в новой вкладке (ответ консультации, D13): target="_blank",
    /// rel="noopener", после текста ссылки — эта разметка (значок и подсказка для экранных дикторов).</param>
    public static string Link(string html, IReadOnlyList<OutgoingLink> links, Func<OutgoingLink, string> hrefFor, string? newTab = null)
    {
        if (links.Count == 0 || html.Length == 0) return html;

        var groups = new List<(string Encoded, List<(string Number, string Href)> Items)>();
        foreach (var g in links.GroupBy(l => l.RawText))
        {
            var items = new List<(string Number, string Href)>();
            var conflict = false;
            foreach (var link in g)
            {
                var href = hrefFor(link);
                var existing = items.FindIndex(i => i.Number == link.NormNumber);
                if (existing < 0) items.Add((link.NormNumber, href));
                else if (items[existing].Href != href) conflict = true;
            }
            if (!conflict && g.Key.Length > 0) groups.Add((WebUtility.HtmlEncode(g.Key), items));
        }

        // Все вхождения; при пересечении побеждает то, что начинается раньше, а при равном начале — длиннее
        var candidates = new List<(int Start, int Length, int Group)>();
        for (var gi = 0; gi < groups.Count; gi++)
        {
            var encoded = groups[gi].Encoded;
            for (var i = html.IndexOf(encoded, StringComparison.Ordinal); i >= 0;
                 i = html.IndexOf(encoded, i + encoded.Length, StringComparison.Ordinal))
            {
                if (IsWordChar(html, i - 1) || IsWordChar(html, i + encoded.Length) || IsInsideTag(html, i)) continue;
                // "§ 5" внутри "§§ 5 bis 7" — это часть другой ссылки
                if (i >= ParagraphEntity.Length && html.AsSpan(i - ParagraphEntity.Length, ParagraphEntity.Length).SequenceEqual(ParagraphEntity)) continue;
                candidates.Add((i, encoded.Length, gi));
            }
        }
        if (candidates.Count == 0) return html;

        var sb = new StringBuilder(html.Length + candidates.Count * 48);
        var position = 0;
        foreach (var c in candidates.OrderBy(c => c.Start).ThenByDescending(c => c.Length))
        {
            if (c.Start < position) continue;
            sb.Append(html, position, c.Start - position);
            sb.Append(Wrap(html.Substring(c.Start, c.Length), groups[c.Group].Items, newTab));
            position = c.Start + c.Length;
        }
        sb.Append(html, position, html.Length - position);
        return sb.ToString();
    }

    private const string ParagraphEntity = "&#167;";

    private static string Wrap(string span, List<(string Number, string Href)> items, string? newTab)
    {
        if (items.Count == 1) return Anchor(items[0].Href, span, newTab);

        var sb = new StringBuilder(span.Length + items.Count * 48);
        var cursor = 0;
        foreach (var (number, href) in items)
        {
            var m = NumberToken(number).Match(span, cursor);
            if (!m.Success) continue;
            sb.Append(span, cursor, m.Index - cursor);
            sb.Append(Anchor(href, m.Value, newTab));
            cursor = m.Index + m.Length;
        }
        sb.Append(span, cursor, span.Length - cursor);
        return sb.ToString();
    }

    private static string Anchor(string href, string innerHtml, string? newTab) => newTab is null
        ? $"<a class=\"gp-ref\" href=\"{WebUtility.HtmlEncode(href)}\">{innerHtml}</a>"
        : $"<a class=\"gp-ref\" href=\"{WebUtility.HtmlEncode(href)}\" target=\"_blank\" rel=\"noopener\">{innerHtml}{newTab}</a>";

    // Номер как отдельное слово; цифры внутри сущностей ("&#167;") не трогаем
    private static Regex NumberToken(string number) =>
        new($@"(?<![\w#&]){Regex.Escape(number)}(?![\w;])", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static bool IsWordChar(string s, int index) =>
        index >= 0 && index < s.Length && char.IsLetterOrDigit(s[index]);

    private static bool IsInsideTag(string html, int index)
    {
        var open = html.LastIndexOf('<', index);
        return open >= 0 && html.LastIndexOf('>', index) < open;
    }
}
