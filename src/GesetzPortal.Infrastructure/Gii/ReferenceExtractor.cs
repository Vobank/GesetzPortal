using System.Text.RegularExpressions;

namespace GesetzPortal.Infrastructure.Gii;

/// <summary>
/// Находит в тексте ссылки на нормы: "§ 573 Abs. 2", "§ 242 BGB", "Art. 3 Abs. 1 GG",
/// "Artikel 20 des Grundgesetzes" (последнее пока без закона — полные названия разберём позже).
/// Первая версия берёт первую норму из перечислений вида "§§ 573 und 574".
/// </summary>
public static partial class ReferenceExtractor
{
    public static IReadOnlyList<GiiReference> Extract(string text)
    {
        var result = new List<GiiReference>();
        var seen = new HashSet<string>();

        foreach (Match m in ReferenceRegex().Matches(text))
        {
            var law = m.Groups["law"].Success ? m.Groups["law"].Value : null;
            var reference = new GiiReference(
                RawText: m.Value.Trim(),
                LawAbbreviation: law,
                NormNumber: m.Groups["num"].Value.ToLowerInvariant(),
                SubsectionNumber: m.Groups["abs"].Success ? m.Groups["abs"].Value.ToLowerInvariant() : null);

            if (seen.Add($"{reference.LawAbbreviation}|{reference.NormNumber}|{reference.SubsectionNumber}"))
                result.Add(reference);
        }

        return result;
    }

    /// <summary>
    /// Сравнимая форма сокращения закона: без пробелов, регистра и с арабскими цифрами вместо римских,
    /// чтобы "SGB II" в тексте совпадало с "SGB 2" в базе.
    /// </summary>
    public static string NormalizeAbbreviation(string abbreviation)
    {
        var s = RomanSuffixRegex().Replace(abbreviation.Trim(), m => " " + RomanToInt(m.Groups[1].Value));
        return s.Replace(" ", "").ToUpperInvariant();
    }

    private static int RomanToInt(string roman)
    {
        var values = new Dictionary<char, int> { ['I'] = 1, ['V'] = 5, ['X'] = 10, ['L'] = 50 };
        var total = 0;
        for (var i = 0; i < roman.Length; i++)
        {
            var v = values[roman[i]];
            total += i + 1 < roman.Length && values[roman[i + 1]] > v ? -v : v;
        }
        return total;
    }

    // § или Art./Artikel, номер, необязательные Abs./Satz/Nr. и необязательное сокращение закона.
    // Сокращение должно начинаться и заканчиваться заглавной буквой (BGB, StGB, AufenthG, SGB II),
    // поэтому обычные слова после ссылки ("§ 5 Die …") за закон не принимаются.
    [GeneratedRegex(
        @"(?:§§?|\bArt\.|\bArtikel)\s*(?<num>\d+[a-z]?)\b" +
        @"(?:\s*(?:Abs\.|Absatz)\s*(?<abs>\d+[a-z]?)\b)?" +
        @"(?:\s*(?:Satz|S\.)\s*\d+\b)?" +
        @"(?:\s*(?:Nr\.|Nummer)\s*\d+[a-z]?\b)?" +
        @"(?:\s*(?:Buchstabe|Buchst\.)\s*[a-z]\b)?" +
        @"(?:\s+(?<law>[A-ZÄÖÜ][A-Za-zÄÖÜäöü\-]*[A-ZÄÖÜ](?:\s(?:[IVXL]+|\d+)\b)?))?")]
    private static partial Regex ReferenceRegex();

    [GeneratedRegex(@"\s([IVXL]+)$")]
    private static partial Regex RomanSuffixRegex();
}
