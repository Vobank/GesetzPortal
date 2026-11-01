using System.Text.RegularExpressions;

namespace GesetzPortal.Core.Laws;

/// <summary>
/// Названия и сокращения законов для показа — так, как их пишут юристы.
/// В базе хранится исходный вид с gesetze-im-internet.de (по нему распознаются ссылки),
/// а на сайте и в цитатах — этот.
/// </summary>
public static partial class LawNames
{
    /// <summary>
    /// Сокращение для показа и цитирования: официальное (amtabk), если есть ("AufenthG", а не
    /// "AufenthG 2004"); книги Социального кодекса — римскими цифрами ("SGB XII", а не "SGB 12").
    /// </summary>
    public static string DisplayAbbreviation(string? official, string juristic)
    {
        var abbreviation = (official ?? juristic).Trim();
        var sgb = SgbArabicRegex().Match(abbreviation);
        return sgb.Success ? $"SGB {ToRoman(int.Parse(sgb.Groups[1].Value))}" : abbreviation;
    }

    /// <summary>
    /// Название для показа: без хвоста "(Artikel 1 des Gesetzes vom 27. Dezember 2003, BGBl. I S. 3022)",
    /// без дублирующих пометок "(SGB)", "(XII)", с типографским тире:
    /// "Sozialgesetzbuch (SGB) Zwölftes Buch (XII) - Sozialhilfe - (Artikel 1 …)" →
    /// "Sozialgesetzbuch Zwölftes Buch – Sozialhilfe".
    /// </summary>
    public static string DisplayTitle(string title)
    {
        var t = EnactingArticleTailRegex().Replace(title, "");
        t = BookMarkerRegex().Replace(t, "");
        t = t.Replace(" - ", " – ");
        t = SpacesRegex().Replace(t, " ").Trim().TrimEnd('-', '–').TrimEnd();
        return t.Length > 0 ? t : title;
    }

    /// <summary>
    /// Части отметки «Stand» с gesetze-im-internet.de, которые говорят об изменениях текста:
    /// "zuletzt geändert durch Art. 6 G v. 23.7.2026 I Nr. 226", "Änderung durch Art. 15 … textlich
    /// nachgewiesen, dokumentarisch noch nicht abschließend bearbeitet". Части разделены " | ".
    /// </summary>
    public static IReadOnlyList<string> AmendmentNotes(string? statusNote) =>
        statusNote is null
            ? []
            : statusNote.Split('|')
                .Select(p => p.Trim().TrimEnd(';').Trim())
                .Where(p => (p.Contains("geändert", StringComparison.OrdinalIgnoreCase)
                        || p.Contains("Änderung", StringComparison.OrdinalIgnoreCase))
                    // "Mittelbare Änderung … ist nicht ausführbar" — не о состоянии текста
                    && !p.Contains("nicht ausführbar", StringComparison.OrdinalIgnoreCase))
                .ToList();

    /// <summary>
    /// Адрес закона на сайте из сокращения для показа: "AufenthG" → "aufenthg", "SGB XII" → "sgb-xii",
    /// "FreizügG/EU" → "freizuegg-eu". Только латинские буквы, цифры и дефис.
    /// </summary>
    public static string UrlSlug(string displayAbbreviation)
    {
        var s = displayAbbreviation.Trim().ToLowerInvariant()
            .Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss");
        s = NonSlugRegex().Replace(s, "-").Trim('-');
        return s;
    }

    private static string ToRoman(int number)
    {
        if (number is <= 0 or >= 40) return number.ToString();
        var result = "";
        foreach (var (value, symbol) in (ReadOnlySpan<(int, string)>)[(10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I")])
            while (number >= value) { result += symbol; number -= value; }
        return result;
    }

    [GeneratedRegex(@"^SGB\s*(\d{1,2})$")]
    private static partial Regex SgbArabicRegex();

    // "(Artikel 1 des Gesetzes vom …)", "(Art. 1 des Gesetzes v. …)" в конце названия
    [GeneratedRegex(@"\s*\((?:Artikel|Art\.)\s*\d+[^()]*\)\s*$")]
    private static partial Regex EnactingArticleTailRegex();

    // "(SGB)", "(XII)" — сокращение и номер книги дублируют "SGB XII" рядом с названием
    [GeneratedRegex(@"\s*\((?:SGB|[IVXL]+)\)")]
    private static partial Regex BookMarkerRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex SpacesRegex();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonSlugRegex();
}
