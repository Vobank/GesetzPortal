using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace GesetzPortal.Infrastructure.Gii;

/// <summary>
/// Превращает &lt;Content&gt; нормы в абзацы: чистый текст (для поиска и ИИ)
/// и HTML (для показа). HTML строится только из белого списка тегов, а весь текст
/// экранируется, поэтому его можно безопасно выводить на страницу.
/// </summary>
public static partial class ContentRenderer
{
    public static IReadOnlyList<GiiSubsection> Render(XElement content)
    {
        var drafts = new List<Draft>();

        foreach (var node in content.Nodes())
        {
            if (node is XText t)
            {
                // Текст прямо в Content встречается редко — добавляем к последнему абзацу
                if (NormalizeWhitespace(t.Value).Length == 0) continue;
                Current(drafts).Append(node);
                continue;
            }

            if (node is not XElement e || IsSkipped(e)) continue;

            if (e.Name.LocalName == "P")
            {
                var plain = NormalizeWhitespace(RenderText(e));
                if (plain.Length == 0) continue;

                var number = SubsectionNumberRegex().Match(plain) is { Success: true } m ? m.Groups[1].Value : null;
                var previous = drafts.LastOrDefault();

                // Ненумерованный абзац после нумерованного — продолжение того же Absatz
                if (number is null && previous?.Number is not null)
                    previous.Append(e);
                else
                    drafts.Add(new Draft(number).Append(e));
            }
            else
            {
                // Списки, таблицы и заголовки вне <P> относятся к предыдущему абзацу
                Current(drafts).Append(e);
            }
        }

        return drafts
            .Select(d => d.Build())
            .Where(s => s.Text.Length > 0)
            .ToList();
    }

    /// <summary>Сжимает пробелы и переводы строк в один пробел и приводит буквы к NFC ("u" + U+0308 → "ü").</summary>
    public static string NormalizeWhitespace(string value) =>
        ReferenceExtractor.ToNfc(WhitespaceRegex().Replace(value.Replace(' ', ' '), " ").Trim());

    private static Draft Current(List<Draft> drafts)
    {
        if (drafts.Count == 0) drafts.Add(new Draft(null));
        return drafts[^1];
    }

    private static bool IsSkipped(XElement e) =>
        e.Name.LocalName is "FnR" or "Footnotes" or "Footnote" or "fussnoten" or "noindex" or "Revision";

    // ---------- Чистый текст ----------

    internal static string RenderText(XNode node)
    {
        var sb = new StringBuilder();
        WriteText(node, sb);
        return sb.ToString();
    }

    private static void WriteText(XNode node, StringBuilder sb)
    {
        switch (node)
        {
            case XText t:
                sb.Append(WhitespaceRegex().Replace(t.Value, " "));
                return;

            case XElement e when IsSkipped(e):
                return;

            case XElement e:
                switch (e.Name.LocalName)
                {
                    case "BR":
                        sb.Append('\n');
                        return;
                    case "IMG":
                        sb.Append(" [Abbildung] ");
                        return;
                    case "DT":
                        sb.Append('\n');
                        WriteChildren(e, sb);
                        sb.Append(' ');
                        return;
                    case "row":
                        sb.Append('\n');
                        var first = true;
                        foreach (var entry in e.Elements("entry"))
                        {
                            if (!first) sb.Append(" | ");
                            WriteChildren(entry, sb);
                            first = false;
                        }
                        return;
                    case "LA":
                        // Строка внутри пункта списка: первая идёт сразу после "1.", следующие — с новой строки
                        if (e.ElementsBeforeSelf().Any()) sb.Append('\n');
                        WriteChildren(e, sb);
                        return;
                    case "P" or "title" or "subtitle" or "table" or "DL":
                        sb.Append('\n');
                        WriteChildren(e, sb);
                        sb.Append('\n');
                        return;
                    default:
                        WriteChildren(e, sb);
                        return;
                }
        }
    }

    private static void WriteChildren(XElement e, StringBuilder sb)
    {
        foreach (var child in e.Nodes()) WriteText(child, sb);
    }

    /// <summary>Убирает лишние пробелы, сохраняя переводы строк между пунктами списков.</summary>
    private static string TidyLines(string text)
    {
        var lines = text.Split('\n')
            .Select(NormalizeWhitespace)
            .Where(l => l.Length > 0);
        return string.Join("\n", lines);
    }

    // ---------- HTML ----------

    private static void WriteHtml(XNode node, StringBuilder sb)
    {
        switch (node)
        {
            case XText t:
                sb.Append(WebUtility.HtmlEncode(ReferenceExtractor.ToNfc(WhitespaceRegex().Replace(t.Value.Replace(' ', ' '), " "))));
                return;

            case XElement e when IsSkipped(e):
                return;

            case XElement e:
                switch (e.Name.LocalName)
                {
                    // Внутри <p> не может быть списка или таблицы — браузер разорвёт абзац
                    case "P" when e.Descendants().Any(d => d.Name.LocalName is "DL" or "table" or "P"):
                        Wrap(e, sb, "<div class=\"gp-p\">", "</div>"); return;
                    case "P": Wrap(e, sb, "<p>", "</p>"); return;
                    case "BR": sb.Append("<br>"); return;
                    case "B": Wrap(e, sb, "<strong>", "</strong>"); return;
                    case "I": Wrap(e, sb, "<em>", "</em>"); return;
                    case "U": Wrap(e, sb, "<u>", "</u>"); return;
                    case "SUP": Wrap(e, sb, "<sup>", "</sup>"); return;
                    case "SUB": Wrap(e, sb, "<sub>", "</sub>"); return;
                    case "title": Wrap(e, sb, "<p class=\"gp-heading\">", "</p>"); return;
                    case "subtitle": Wrap(e, sb, "<p class=\"gp-subheading\">", "</p>"); return;
                    case "IMG": sb.Append("<span class=\"gp-figure\">[Abbildung]</span>"); return;
                    case "DL": Wrap(e, sb, "<dl class=\"gp-list\">", "</dl>"); return;
                    case "DT": Wrap(e, sb, "<dt>", "</dt>"); return;
                    case "DD": Wrap(e, sb, "<dd>", "</dd>"); return;
                    case "LA": Wrap(e, sb, "<div>", "</div>"); return;
                    case "table": Wrap(e, sb, "<div class=\"gp-table\"><table>", "</table></div>"); return;
                    case "thead": Wrap(e, sb, "<thead>", "</thead>"); return;
                    case "tbody": Wrap(e, sb, "<tbody>", "</tbody>"); return;
                    case "row": Wrap(e, sb, "<tr>", "</tr>"); return;
                    case "entry": Wrap(e, sb, "<td>", "</td>"); return;
                    case "colspec" or "spanspec": return;
                    default:
                        // Неизвестный тег: выводим только содержимое, без самого тега
                        foreach (var child in e.Nodes()) WriteHtml(child, sb);
                        return;
                }
        }
    }

    private static void Wrap(XElement e, StringBuilder sb, string open, string close)
    {
        sb.Append(open);
        foreach (var child in e.Nodes()) WriteHtml(child, sb);
        sb.Append(close);
    }

    private sealed class Draft(string? number)
    {
        private readonly List<XNode> _nodes = [];

        public string? Number { get; } = number;

        public Draft Append(XNode node)
        {
            _nodes.Add(node);
            return this;
        }

        public GiiSubsection Build()
        {
            var text = new StringBuilder();
            var html = new StringBuilder();
            foreach (var node in _nodes)
            {
                WriteText(node, text);
                text.Append('\n');
                if (node is XText)
                {
                    html.Append("<p>");
                    WriteHtml(node, html);
                    html.Append("</p>");
                }
                else
                {
                    WriteHtml(node, html);
                }
            }

            var plain = TidyLines(text.ToString());
            return new GiiSubsection(Number, plain, html.ToString(), ReferenceExtractor.Extract(plain));
        }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"^\((\d+[a-z]?)\)")]
    private static partial Regex SubsectionNumberRegex();
}
