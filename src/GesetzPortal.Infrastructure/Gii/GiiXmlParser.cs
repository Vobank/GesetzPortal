using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using GesetzPortal.Core.Laws;

namespace GesetzPortal.Infrastructure.Gii;

/// <summary>
/// Разбирает XML закона с gesetze-im-internet.de (формат gii-norm.dtd).
/// Файл — это список элементов &lt;norm&gt;: первый содержит данные о законе,
/// дальше идут элементы оглавления (gliederungseinheit) и сами нормы (enbez + текст).
/// </summary>
public static partial class GiiXmlParser
{
    public static GiiLaw Parse(Stream xml)
    {
        // Файлы ссылаются на внешний DTD. Не загружаем его: это медленно и небезопасно.
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            IgnoreComments = true,
        };
        using var reader = XmlReader.Create(xml, settings);
        return Parse(XDocument.Load(reader, LoadOptions.PreserveWhitespace));
    }

    public static GiiLaw Parse(XDocument document)
    {
        var norms = document.Root?.Elements("norm").ToList()
            ?? throw new FormatException("Ожидался корневой элемент <dokumente> с элементами <norm>.");
        if (norms.Count == 0)
            throw new FormatException("В документе нет ни одного элемента <norm>.");

        // Данные о законе — в первом элементе, у которого есть полное название
        var head = norms.FirstOrDefault(n => n.Element("metadaten")?.Element("langue") is not null) ?? norms[0];
        var headMeta = head.Element("metadaten")!;

        var structure = new List<GiiStructureNode>();
        var result = new List<GiiNorm>();
        string? currentStructureCode = null;
        var order = 0;

        foreach (var norm in norms)
        {
            var meta = norm.Element("metadaten");
            if (meta is null) continue;

            var unit = meta.Element("gliederungseinheit");
            var designation = Clean(meta.Element("enbez"));

            if (unit is not null && designation is null)
            {
                var code = Clean(unit.Element("gliederungskennzahl"));
                var bez = Clean(unit.Element("gliederungsbez"));
                if (code is null || bez is null) continue;

                structure.Add(new GiiStructureNode(code, bez, Clean(unit.Element("gliederungstitel")), ++order));
                currentStructureCode = code;
                continue;
            }

            if (designation is null) continue;

            // Оглавление закона дублирует структуру и засоряет поиск
            if (designation.StartsWith("Inhaltsübersicht", StringComparison.OrdinalIgnoreCase)
                || designation.StartsWith("Inhaltsverzeichnis", StringComparison.OrdinalIgnoreCase)) continue;

            var sourceId = norm.Attribute("doknr")?.Value;
            if (string.IsNullOrWhiteSpace(sourceId)) continue;

            var content = norm.Element("textdaten")?.Element("text")?.Element("Content");
            var subsections = content is null ? [] : ContentRenderer.Render(content);
            var (kind, number) = ClassifyDesignation(designation);
            var title = Clean(meta.Element("titel"));

            result.Add(new GiiNorm(
                SourceId: sourceId.Trim(),
                Kind: kind,
                Designation: designation,
                Number: number,
                Title: title,
                Order: ++order,
                StructureCode: currentStructureCode,
                IsRepealed: IsRepealed(title, subsections),
                Subsections: subsections));
        }

        UniqueNumbers(result);

        return new GiiLaw(
            Abbreviation: Clean(headMeta.Element("jurabk")) ?? Clean(headMeta.Element("amtabk"))
                ?? throw new FormatException("У закона нет сокращения (jurabk)."),
            OfficialAbbreviation: Clean(headMeta.Element("amtabk")),
            Title: Clean(headMeta.Element("langue")) ?? Clean(headMeta.Element("kurzue"))
                ?? throw new FormatException("У закона нет названия (langue)."),
            ShortTitle: Clean(headMeta.Element("kurzue")),
            EnactedOn: ParseDate(Clean(headMeta.Element("ausfertigung-datum"))),
            PublicationReference: FormatPublication(headMeta.Element("fundstelle")),
            StatusNote: FormatStatus(headMeta),
            StructureNodes: structure,
            Norms: result);
    }

    /// <summary>
    /// Повторные номера приложений и прочих частей внутри закона («Anhang» ×4 в BKatV, «Anlage» ×2 в SGB XII):
    /// второе и следующие получают порядковый номер — «anhang», «anhang-2», «anhang-3». Иначе у них общий адрес
    /// на сайте и общая ссылка. Параграфы и статьи не трогаются: их номера — часть ссылок.
    /// </summary>
    private static void UniqueNumbers(List<GiiNorm> norms)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < norms.Count; i++)
        {
            var n = norms[i];
            if (n.Number is not { } number || n.Kind is NormKind.Section or NormKind.Article) continue;
            var count = seen[number] = seen.GetValueOrDefault(number) + 1;
            if (count > 1) norms[i] = n with { Number = $"{number}-{count}" };
        }
    }

    /// <summary>"§ 535a" → (Section, "535a"); "Art 1" → (Article, "1"); "Anlage 2" → (Annex, "anlage-2").</summary>
    public static (NormKind Kind, string? Number) ClassifyDesignation(string designation)
    {
        var d = designation.Trim();

        var m = SectionRegex().Match(d);
        if (m.Success) return (NormKind.Section, Slugify(m.Groups["rest"].Value));

        m = ArticleRegex().Match(d);
        if (m.Success) return (NormKind.Article, Slugify(m.Groups["rest"].Value));

        if (d.StartsWith("Anlage", StringComparison.OrdinalIgnoreCase))
            return (NormKind.Annex, Slugify(d));

        if (d.StartsWith("Eingangsformel", StringComparison.OrdinalIgnoreCase)
            || d.StartsWith("Präambel", StringComparison.OrdinalIgnoreCase)
            || d.StartsWith("Praeambel", StringComparison.OrdinalIgnoreCase))
            return (NormKind.Preamble, Slugify(d));

        return (NormKind.Other, Slugify(d));
    }

    /// <summary>Безопасный фрагмент URL: "104 bis 106" → "104-bis-106", "535a" → "535a".</summary>
    internal static string? Slugify(string value)
    {
        var s = value.Trim().ToLowerInvariant()
            .Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss");
        s = NonSlugCharsRegex().Replace(s, "-").Trim('-');
        return s.Length == 0 ? null : s;
    }

    private static bool IsRepealed(string? title, IReadOnlyList<GiiSubsection> subsections)
    {
        if (title is not null && title.Contains("weggefallen", StringComparison.OrdinalIgnoreCase)) return true;
        if (subsections.Count == 0) return true;
        return subsections.Count == 1
            && subsections[0].Text.Trim('-', ' ', '(', ')').Equals("weggefallen", StringComparison.OrdinalIgnoreCase);
    }

    private static string? FormatPublication(XElement? fundstelle)
    {
        if (fundstelle is null) return null;
        var periodikum = Clean(fundstelle.Element("periodikum"));
        var zitstelle = Clean(fundstelle.Element("zitstelle"));
        var value = string.Join(" ", new[] { periodikum, zitstelle }.Where(x => x is not null));
        return value.Length == 0 ? null : value;
    }

    private static string? FormatStatus(XElement meta)
    {
        var parts = meta.Elements("standangabe")
            .Select(s => Clean(s.Element("standkommentar")))
            .Where(s => s is not null)
            .ToList();
        return parts.Count == 0 ? null : string.Join(" | ", parts);
    }

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : null;

    /// <summary>Текст элемента без сносок и с нормализованными пробелами.</summary>
    internal static string? Clean(XElement? element)
    {
        if (element is null) return null;
        // <BR/> — пробел: «(zu Nummer 11 der Anlage)<BR/>Tabelle 1» → «… Anlage) Tabelle 1»
        var text = string.Concat(element.DescendantNodes()
            .Where(n => !n.Ancestors().Any(a => a.Name.LocalName is "FnR" or "fussnoten" or "Footnotes"))
            .Select(n => n switch
            {
                XText t => t.Value,
                XElement { Name.LocalName: "BR" } => " ",
                _ => "",
            }));
        text = ContentRenderer.NormalizeWhitespace(text);
        return text.Length == 0 ? null : text;
    }

    [GeneratedRegex(@"^§§?\s*(?<rest>.+)$")]
    private static partial Regex SectionRegex();

    [GeneratedRegex(@"^Art(?:ikel|\.)?\s+(?<rest>\S.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex ArticleRegex();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonSlugCharsRegex();
}
