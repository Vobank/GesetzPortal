using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using GesetzPortal.Ai.Consultation;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Reading;

namespace GesetzPortal.Web.Consultation;

/// <summary>
/// Текст ответа консультации → безопасный HTML (решение C11). Текст модели экранируется целиком; добавляются только
/// абзацы, списки, &lt;strong&gt; (из **…**) и ссылки, которые построил код по проверке ссылок (C2):
/// <list type="bullet">
/// <item>норма была среди показанных модели или на неё ссылается их текст — ссылка на страницу нормы, сразу на нужный
///   абзац, в новой вкладке (D13, docs/design-brief.md, раздел 8: значок «новая вкладка», подсказка для экранных
///   дикторов, новая вкладка не получает доступа к странице ответа — rel="noopener");</item>
/// <item>норма есть, но модели не показывалась — без ссылки, пометка «nicht geprüft»;</item>
/// <item>прочее (номер без закона, закон не загружен) — просто текст. Выдуманную норму страница не показывает вовсе.</item>
/// </list>
/// </summary>
public sealed partial class AnswerHtml(IReadOnlyList<CheckedCitation> citations, string lang, string uncheckedLabel, string newTabHint)
{
    /// <summary>Значок «новая вкладка» и та же подсказка текстом для экранных дикторов — после текста ссылки.</summary>
    public static string NewTabMarkup(string hint) =>
        "<svg class=\"new-tab\" viewBox=\"0 0 12 12\" aria-hidden=\"true\" focusable=\"false\"><path d=\"M5 2.5H2.5v7h7V7M7 2.5h2.5V5M9.5 2.5 5.5 6.5\"/></svg>"
        + $"<span class=\"visually-hidden\"> ({WebUtility.HtmlEncode(hint)})</span>";

    private readonly string _newTab = NewTabMarkup(newTabHint);

    private readonly Dictionary<string, CheckedCitation> _byLabel = citations
        .GroupBy(c => c.Text).ToDictionary(g => g.Key, g => g.First());

    /// <summary>Якорь нормы в колонке «Normen»: "norm-bgb-536".</summary>
    public static string NormAnchor(string lawSlug, string segment) =>
        "norm-" + lawSlug + "-" + AnchorRegex().Replace(segment.ToLowerInvariant(), "-");

    /// <summary>Абзац ответа: строки-пункты («- », «1. ») — список, остальные строки — через перенос.</summary>
    public string Paragraph(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
        if (lines.Count > 0 && lines.All(l => BulletRegex().IsMatch(l)))
        {
            var ordered = lines.All(l => NumberedRegex().IsMatch(l));
            var tag = ordered ? "ol" : "ul";
            return $"<{tag}>" + string.Concat(lines.Select(l => "<li>" + Line(BulletRegex().Replace(l, "")) + "</li>")) + $"</{tag}>";
        }
        return "<p>" + string.Join("<br>", lines.Select(Line)) + "</p>";
    }

    /// <summary>Одна строка: экранирование, ссылки на нормы, **жирный**.</summary>
    public string Line(string line)
    {
        var html = WebUtility.HtmlEncode(line);
        var links = new List<OutgoingLink>();
        var hrefs = new Dictionary<OutgoingLink, string>();
        var outside = new List<string>();

        foreach (var r in ReferenceExtractor.Extract(line))
        {
            if (r.IsExternal || r.LawAbbreviation is null) continue;
            var label = $"{(r.Kind == NormKind.Article ? "Art." : "§")} {r.NormNumber} {r.LawAbbreviation}";
            if (!_byLabel.TryGetValue(label, out var c)) continue;
            switch (c.Kind)
            {
                case CitationKind.Shown or CitationKind.MentionedInShown when c.LawSlug is not null && c.Segment is not null:
                {
                    var link = new OutgoingLink(r.RawText, r.NormNumber, c.LawSlug, c.Segment, r.SubsectionNumber);
                    links.Add(link);
                    hrefs[link] = Citation.UrlFor(lang, c.LawSlug, c.Segment, r.SubsectionNumber);
                    break;
                }
                case CitationKind.Outside:
                    outside.Add(r.RawText);
                    break;
            }
        }

        html = ReferenceLinker.Link(html, links, l => hrefs[l], _newTab);
        foreach (var raw in outside.Distinct())
        {
            var encoded = WebUtility.HtmlEncode(raw);
            var i = html.IndexOf(encoded, StringComparison.Ordinal);
            if (i >= 0)
                html = html.Insert(i + encoded.Length, $" <span class=\"answer-unchecked\">({WebUtility.HtmlEncode(uncheckedLabel)})</span>");
        }
        return BoldRegex().Replace(html, "<strong>$1</strong>");
    }

    /// <summary>Текст нормы для колонки: абзацы — по строкам.</summary>
    public static string NormText(string text)
    {
        var sb = new StringBuilder();
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
            if (line.Trim().Length > 0) sb.Append("<p>").Append(WebUtility.HtmlEncode(line.Trim())).Append("</p>");
        return sb.ToString();
    }

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex AnchorRegex();

    [GeneratedRegex(@"^\s*(?:[-*•]|\d+[.)])\s+")]
    private static partial Regex BulletRegex();

    [GeneratedRegex(@"^\s*\d+[.)]\s+")]
    private static partial Regex NumberedRegex();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex BoldRegex();
}
