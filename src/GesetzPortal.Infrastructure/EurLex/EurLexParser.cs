using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;

namespace GesetzPortal.Infrastructure.EurLex;

/// <summary>
/// Разбор акта ЕС в формате XHTML Бюро публикаций ЕС (тот же текст, что на EUR-Lex; решение владельца 05.11.2026 — проба
/// импорта регламентов об убежище, D45). Результат — те же промежуточные данные, что у gesetze-im-internet.de
/// (<see cref="GiiLaw"/>), чтобы импортёр, страницы и поиск работали без изменений.
/// <list type="bullet">
/// <item>Статья («Artikel 36», <c>div.eli-subdivision#art_36</c>) — норма вида Article, обозначение «Art. 36», номер «36».</item>
/// <item>Пронумерованный абзац («(1)», <c>div#036.001</c>) — абзац с номером «1» («004.003A» → «3a»); текст до первого
/// пронумерованного абзаца и статьи без нумерации — абзац без номера.</item>
/// <item>Перечни (таблица «a) | текст») — список <c>dl.gp-list</c>, как у немецких законов.</item>
/// <item>Части, главы, разделы (<c>prt_</c>, <c>cpt_</c>, <c>sct_</c>) — оглавление.</item>
/// <item>Не берутся (проба): вступительная часть и соображения (Erwägungsgründe), приложения, сноски.</item>
/// </list>
/// </summary>
public static partial class EurLexParser
{
    private static readonly XNamespace X = "http://www.w3.org/1999/xhtml";

    public static GiiLaw Parse(Stream xhtml)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(xhtml, settings);
        return Parse(XDocument.Load(reader, LoadOptions.None));
    }

    public static GiiLaw Parse(XDocument document)
    {
        var body = document.Root!.Element(X + "body") ?? throw new FormatException("В документе ЕС нет <body>.");
        var docTitles = body.Descendants(X + "p").Where(p => HasClass(p, "oj-doc-ti")).Select(TextOf).Where(t => t.Length > 0).ToList();
        if (docTitles.Count < 2) throw new FormatException("В документе ЕС нет заголовка акта (oj-doc-ti).");
        var number = ActNumberRegex().Match(docTitles[0]) is { Success: true } m ? m.Value : throw new FormatException($"Не найден номер акта: «{docTitles[0]}».");
        var actType = ActTypeName(docTitles[0]);
        var sourcePrefix = $"{actType.Abbreviation.Replace(' ', '-')}-EU-{number.Replace('/', '-')}";
        var title = string.Join(" ", docTitles.TakeWhile(t => !t.StartsWith("ANHANG", StringComparison.Ordinal)).Take(3).Select(NormalizeCase));

        var header = (string cls) => body.Descendants(X + "p").FirstOrDefault(p => HasClass(p, cls)) is { } p ? TextOf(p) : null;
        var publication = header("oj-hd-coll") is { } coll && header("oj-hd-uniq") is { } uniq && header("oj-hd-date") is { } date
            ? $"ABl. {coll.Replace("Reihe ", "")}, {uniq}, {date}"
            : null;

        var structure = new List<GiiStructureNode>();
        var norms = new List<GiiNorm>();
        var codes = new Dictionary<XElement, string>();
        var counters = new Dictionary<string, int>();
        foreach (var div in body.Descendants(X + "div"))
        {
            var id = (string?)div.Attribute("id");
            if (id is null) continue;
            if (StructureIdRegex().IsMatch(id) && !HasClass(div, "eli-title"))
            {
                var parentCode = div.Ancestors(X + "div").Select(a => codes.GetValueOrDefault(a)).FirstOrDefault(c => c is not null) ?? "";
                var n = counters[parentCode] = counters.GetValueOrDefault(parentCode) + 1;
                var code = parentCode + n.ToString("000", CultureInfo.InvariantCulture);
                codes[div] = code;
                var designation = div.Elements(X + "p").FirstOrDefault(p => HasClass(p, "oj-ti-section-1")) is { } d ? NormalizeCase(TextOf(d)) : id;
                var heading = div.Elements(X + "div").FirstOrDefault(e => HasClass(e, "eli-title")) is { } t ? NormalizeCase(TextOf(t)) : null;
                structure.Add(new GiiStructureNode(code, designation, heading, structure.Count + 1));
                continue;
            }
            if (!HasClass(div, "eli-subdivision") || ArticleIdRegex().Match(id) is not { Success: true } art) continue;

            var articleNumber = art.Groups[1].Value.Trim();
            var articleTitle = div.Elements(X + "div").FirstOrDefault(e => HasClass(e, "eli-title")) is { } at ? TextOf(at) : null;
            var structureCode = div.Ancestors(X + "div").Select(a => codes.GetValueOrDefault(a)).FirstOrDefault(c => c is not null);
            norms.Add(new GiiNorm(
                // Номер источника нормы уникален во всей базе: «art_36» есть в каждом акте ЕС → «VO-EU-2024-1348/art_36»
                SourceId: $"{sourcePrefix}/{id}",
                Kind: NormKind.Article,
                Designation: $"Art. {articleNumber}",
                Number: articleNumber,
                Title: articleTitle,
                Order: norms.Count + 1,
                StructureCode: structureCode,
                IsRepealed: false,
                Subsections: Subsections(div)));
        }

        return new GiiLaw(
            Abbreviation: $"{actType.Abbreviation} (EU) {number}",
            OfficialAbbreviation: null,
            Title: title,
            ShortTitle: null,
            EnactedOn: EnactedOn(docTitles),
            PublicationReference: publication,
            StatusNote: "Ursprüngliche Fassung aus dem Amtsblatt der EU (Quelle: EUR-Lex); spätere Änderungen sind nicht eingearbeitet.",
            StructureNodes: structure,
            Norms: norms);
    }

    /// <summary>Абзацы статьи: «(1)» → номер «1»; текст без номера (вступление, статья без абзацев) — абзац без номера.</summary>
    private static IReadOnlyList<GiiSubsection> Subsections(XElement article)
    {
        var result = new List<GiiSubsection>();
        var loose = new List<XElement>();
        foreach (var child in article.Elements())
        {
            var id = (string?)child.Attribute("id");
            if (HasClass(child, "eli-title") || HasClass(child, "oj-ti-art")) continue;
            if (child.Name == X + "div" && id is not null && ParagraphIdRegex().Match(id) is { Success: true } pm)
            {
                if (loose.Count > 0) { result.Add(Build(null, loose)); loose = []; }
                var number = int.Parse(pm.Groups[1].Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)
                    + pm.Groups[2].Value.ToLowerInvariant();
                result.Add(Build(number, child.Elements().ToList()));
            }
            else loose.Add(child);
        }
        if (loose.Count > 0) result.Add(Build(null, loose));
        return result;
    }

    private static GiiSubsection Build(string? number, IReadOnlyList<XElement> blocks)
    {
        var text = new StringBuilder();
        var html = new StringBuilder();
        foreach (var block in blocks) Block(block, text, html);
        var plain = string.Join('\n', text.ToString().Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
        return new GiiSubsection(number, plain, html.ToString(), ReferenceExtractor.Extract(plain));
    }

    /// <summary>Блок: абзац текста или перечень (таблица «метка | текст», вложенные перечни — внутри текста пункта).</summary>
    private static void Block(XElement e, StringBuilder text, StringBuilder html)
    {
        if (e.Name == X + "p")
        {
            var inline = Inline(e);
            if (inline.Text.Length == 0) return;
            text.Append(inline.Text).Append('\n');
            html.Append("<p>").Append(inline.Html).Append("</p>");
        }
        else if (e.Name == X + "table")
        {
            html.Append("<dl class=\"gp-list\">");
            foreach (var row in e.Descendants(X + "tr").Where(r => r.Ancestors(X + "table").First() == e))
            {
                var cells = row.Elements(X + "td").ToList();
                if (cells.Count < 2) { foreach (var c in cells) foreach (var b in c.Elements()) Block(b, text, html); continue; }
                var label = Inline(cells[0]).Text;
                text.Append(label).Append(' ');
                html.Append("<dt>").Append(Escape(label)).Append("</dt><dd>");
                foreach (var b in cells[1].Elements()) Block(b, text, html);
                html.Append("</dd>");
            }
            html.Append("</dl>");
        }
        else foreach (var child in e.Elements()) Block(child, text, html);
    }

    /// <summary>Строчный текст: курсив и жирный — как в законах; маркеры сносок «(1)» убираются.</summary>
    private static (string Text, string Html) Inline(XElement e)
    {
        var text = new StringBuilder();
        var html = new StringBuilder();
        void Walk(XNode node)
        {
            switch (node)
            {
                case XText t:
                    text.Append(t.Value);
                    html.Append(Escape(t.Value));
                    break;
                case XElement el when el.Name == X + "a" && ((string?)el.Attribute("href"))?.StartsWith("#ntr", StringComparison.Ordinal) == true:
                    break;
                case XElement el when el.Name == X + "span" && HasClass(el, "oj-italic"):
                    html.Append("<em>"); foreach (var c in el.Nodes()) Walk(c); html.Append("</em>");
                    break;
                case XElement el when el.Name == X + "span" && HasClass(el, "oj-bold"):
                    html.Append("<strong>"); foreach (var c in el.Nodes()) Walk(c); html.Append("</strong>");
                    break;
                case XElement el when el.Name == X + "span" && HasClass(el, "oj-super"):
                    html.Append("<sup>"); foreach (var c in el.Nodes()) Walk(c); html.Append("</sup>");
                    break;
                case XElement el:
                    foreach (var c in el.Nodes()) Walk(c);
                    break;
            }
        }
        foreach (var n in e.Nodes()) Walk(n);
        return (Tidy(text.ToString()), TidyHtml(html.ToString()));
    }

    private static string TextOf(XElement e) => Inline(e).Text;

    /// <summary>Экранирование только служебных знаков HTML: буквы (ü, „“) остаются как есть, неразрывный пробел — обычный.</summary>
    private static string Escape(string s) =>
        s.Replace('\u00a0', ' ').Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    private static string Tidy(string s) => SpacesRegex().Replace(s.Replace('\u00a0', ' '), " ").Trim();

    private static string TidyHtml(string s) => SpacesRegex().Replace(s.Replace('\u00a0', ' '), " ").Trim();

    private static bool HasClass(XElement e, string cls) =>
        ((string?)e.Attribute("class"))?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(cls) == true;

    /// <summary>Вид акта для сокращения: Verordnung → «VO», Richtlinie → «RL», Durchführungsverordnung → «DVO».</summary>
    private static (string Abbreviation, string Name) ActTypeName(string firstTitleLine)
    {
        var upper = firstTitleLine.ToUpperInvariant();
        if (upper.StartsWith("DURCHFÜHRUNGSVERORDNUNG", StringComparison.Ordinal)) return ("DVO", "Durchführungsverordnung");
        if (upper.StartsWith("DELEGIERTE VERORDNUNG", StringComparison.Ordinal)) return ("Delegierte VO", "Delegierte Verordnung");
        if (upper.StartsWith("VERORDNUNG", StringComparison.Ordinal)) return ("VO", "Verordnung");
        if (upper.StartsWith("RICHTLINIE", StringComparison.Ordinal)) return ("RL", "Richtlinie");
        return ("EU-Rechtsakt", "Rechtsakt");
    }

    /// <summary>Заголовки ЕС набраны прописными: «VERORDNUNG (EU) 2024/1348 DES EUROPÄISCHEN PARLAMENTS UND DES RATES».</summary>
    public static string NormalizeCase(string s)
    {
        if (s.Any(char.IsLower)) return s;
        var words = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lowerWords = new HashSet<string>(StringComparer.Ordinal) { "DES", "DER", "UND", "DIE", "DEN", "DEM", "ZUR", "ZUM", "VON", "VOM", "FÜR", "IN", "IM", "MIT", "ÜBER", "BEI", "AUF", "ZU", "AUS" };
        return string.Join(' ', words.Select((w, i) =>
            i > 0 && lowerWords.Contains(w) ? w.ToLowerInvariant()
            : RomanRegex().IsMatch(w) || w.Any(char.IsDigit) || w.StartsWith('(') ? w
            : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
    }

    private static DateOnly? EnactedOn(IEnumerable<string> titles)
    {
        foreach (var t in titles)
            if (DateRegex().Match(t) is { Success: true } m
                && DateOnly.TryParseExact($"{m.Groups[1].Value}. {m.Groups[2].Value} {m.Groups[3].Value}", "d. MMMM yyyy",
                    CultureInfo.GetCultureInfo("de-DE"), DateTimeStyles.None, out var date))
                return date;
        return null;
    }

    [GeneratedRegex(@"\d{4}/\d+")]
    private static partial Regex ActNumberRegex();

    [GeneratedRegex(@"^(?:(?:prt|cpt|sct|tis)_[^.]+)(?:\.(?:prt|cpt|sct|tis)_[^.]+)*$")]
    private static partial Regex StructureIdRegex();

    [GeneratedRegex(@"^art_([^.]+)$")]
    private static partial Regex ArticleIdRegex();

    [GeneratedRegex(@"^\d{3}\.(\d{3})([A-Za-z]?)$")]
    private static partial Regex ParagraphIdRegex();

    [GeneratedRegex(@"vom (\d{1,2})\. (\p{L}+) (\d{4})")]
    private static partial Regex DateRegex();

    [GeneratedRegex(@"^[IVXLC]+$")]
    private static partial Regex RomanRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}
