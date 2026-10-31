using System.Text.RegularExpressions;
using GesetzPortal.Core.Laws;

namespace GesetzPortal.Infrastructure.Gii;

/// <summary>
/// Находит в тексте ссылки на нормы и определяет, на какой закон они указывают:
/// <list type="bullet">
/// <item>"§ 242 BGB", "§ 7 Abs. 2 SGB II" — по сокращению;</item>
/// <item>"§ 129b Abs. 1, des Strafgesetzbuches", "§§ 52 bis 54 der Abgabenordnung" — по полному названию;</item>
/// <item>"§ 20 des Zweiten Buches Sozialgesetzbuch" — книги SGB превращаются в сокращение "SGB 2";</item>
/// <item>"Artikel 4 der Verordnung (EU) 2020/1784" — внешний акт, не связывается;</item>
/// <item>"§ 573 Abs. 2" без закона — тот же закон.</item>
/// </list>
/// В перечислениях ("§§ 176c, 176d, 211 des Strafgesetzbuches") закон относится ко всем номерам.
/// </summary>
public static partial class ReferenceExtractor
{
    public static IReadOnlyList<GiiReference> Extract(string text)
    {
        var result = new List<GiiReference>();
        var seen = new HashSet<string>();

        foreach (Match m in ReferenceRegex().Matches(text))
        {
            var kind = m.Groups["head"].Value.StartsWith('§') ? NormKind.Section : NormKind.Article;
            var (abbreviation, name, isExternal) = ResolveTail(m);
            var raw = m.Value.Trim().TrimEnd(',');

            foreach (var item in ParseItems(m.Groups["items"].Value))
            {
                var reference = new GiiReference(raw, kind, item.Number, item.Subsection, abbreviation, name, isExternal);
                var key = $"{kind}|{abbreviation}|{name}|{isExternal}|{item.Number}|{item.Subsection}";
                if (seen.Add(key)) result.Add(reference);
            }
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

    /// <summary>
    /// Сравнимая форма названия закона без падежных окончаний: "des Bürgerlichen Gesetzbuchs" и
    /// "Bürgerliches Gesetzbuch" дают одинаковый ключ "bürgerlich gesetzbuch".
    /// </summary>
    public static string LawNameKey(string name)
    {
        var words = NonLetterRegex().Split(name.ToLowerInvariant())
            .Where(w => w.Length > 0)
            .Select(StripCaseEnding);
        return string.Join(" ", words);
    }

    // Окончания снимаются до двух раз: "abkommens" → "abkommen" → "abkomm" и "abkommen" → "abkomm"
    // сходятся к одной основе. Короткие слова ("für", "über") не трогаем.
    private static string StripCaseEnding(string word)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            var stripped = false;
            foreach (var ending in (ReadOnlySpan<string>)["es", "en", "er", "em", "s", "e"])
            {
                if (word.EndsWith(ending, StringComparison.Ordinal) && word.Length - ending.Length >= 4)
                {
                    word = word[..^ending.Length];
                    stripped = true;
                    break;
                }
            }
            if (!stripped) break;
        }
        return word;
    }

    private static (string? Abbreviation, string? Name, bool IsExternal) ResolveTail(Match m)
    {
        if (m.Groups["external"].Success) return (null, null, true);

        if (m.Groups["law"].Success) return (m.Groups["law"].Value, null, false);

        if (m.Groups["name"].Success)
        {
            var name = WhitespaceRegex().Replace(m.Groups["name"].Value, " ").Trim();
            var sgb = SgbBookRegex().Match(name);
            if (sgb.Success && SgbOrdinals.TryGetValue(sgb.Groups["ord"].Value.ToLowerInvariant(), out var book))
                return ($"SGB {book}", null, false);
            return (null, name, false);
        }

        return (null, null, false);
    }

    private static IEnumerable<(string Number, string? Subsection)> ParseItems(string items)
    {
        foreach (Match item in ItemRegex().Matches(items))
        {
            var number = item.Groups["num"].Value.ToLowerInvariant();
            var subsection = item.Groups["abs"].Success ? item.Groups["abs"].Value.ToLowerInvariant() : null;
            yield return (number, subsection);
        }
    }

    private static readonly Dictionary<string, int> SgbOrdinals = new()
    {
        ["erst"] = 1, ["zweit"] = 2, ["dritt"] = 3, ["viert"] = 4, ["fünft"] = 5, ["sechst"] = 6,
        ["siebt"] = 7, ["acht"] = 8, ["neunt"] = 9, ["zehnt"] = 10, ["elft"] = 11, ["zwölft"] = 12,
        ["dreizehnt"] = 13, ["vierzehnt"] = 14,
    };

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

    // ---------- Регулярные выражения ----------

    // Номер с уточнениями: "129b Abs. 1 Satz 2 Nr. 3 Buchstabe a". Перечисления внутри уточнений
    // ("Satz 1 und 2", "Nr. 1 bis 3") относятся к уточнению, а не считаются новыми нормами.
    private const string NumList = @"\d+[a-z]?\b(?:\s*(?:,|und|oder|bis|sowie)\s*\d+[a-z]?\b)*";
    private const string Qualifier =
        @"(?:\s*(?:Abs\.|Absatz|Absätze|Abs)\s*" + NumList +
        @"|\s*(?:Unterabsatz|Unterabs\.|UAbs\.)\s*" + NumList +
        @"|\s*(?:Satz|Sätze|S\.)\s*" + NumList +
        @"|\s*(?:Halbsatz|Halbs\.)\s*\d+\b" +
        @"|\s*(?:Nr\.|Nummer|Nummern)\s*" + NumList +
        @"|\s*(?:Buchstabe|Buchstaben|Buchst\.)\s*[a-z]\b(?:\s*(?:,|und|oder|bis)\s*[a-z]\b)*" +
        @"|\s*(?:Alternative|Alt\.|Variante|Var\.)\s*\d+\b)";
    private const string Item = @"\d+[a-z]?\b" + Qualifier + "*";

    // Окончание названия закона: Strafgesetzbuch(es), Aufenthaltsgesetz(es), Abgabenordnung, Abkommen(s) …
    private const string LawWord =
        @"(?:[Gg]esetzbuch(?:es|s|e)?|[Gg]esetz(?:es|s)?|[Oo]rdnung|[Aa]bkommens?|[Üü]bereinkommens?|[Vv]ertrag(?:es|s)?|[Kk]onvention)";
    private const string CompoundLawWord = @"(?=[A-ZÄÖÜ])[A-Za-zÄÖÜäöüß\-]*?" + LawWord;

    [GeneratedRegex(
        @"(?<head>§§?|\bArt\.|\bArtikel[n]?\b)\s*" +
        @"(?<items>" + Item + @"(?:\s*(?:,|und|oder|bis|sowie|bzw\.)\s*" + Item + @")*)" +
        @"(?:" +
            // Регламент, директива, решение ЕС: внешний акт
            @"(?<external>,?\s+(?:der|des)\s+(?:Delegierten\s+)?(?:Durchführungsverordnung|Verordnung|Durchführungsrichtlinie|Richtlinie|Beschlusses|Beschluss|Rahmenbeschlusses)\s*(?:\((?:EU|EG|EWG|Euratom)\)|\d+/\d+/(?:EU|EG|EWG)|Nr\.))" +
            // Полное название с артиклем: "des Bürgerlichen Gesetzbuchs", "der Abgabenordnung"
            @"|,?\s+(?:des|der)\s+(?<name>(?:[A-ZÄÖÜ][a-zäöüß]+\s+){0,3}" + CompoundLawWord + @")(?![\wäöüß])" +
            // Сокращение: "BGB", "SGB II", "FreizügG/EU" — целиком, без обрезки на дефисе
            @"|\s+(?<law>[A-ZÄÖÜ][A-Za-zÄÖÜäöü\-]*[A-ZÄÖÜ](?:/[A-Z]+)?(?:\s(?:[IVXL]+|\d+)\b)?)(?![\wäöüß\-])" +
            // Название без артикля, одним словом: "Altersvorsorgeverträge-Zertifizierungsgesetz"
            @"|\s+(?<name>[A-ZÄÖÜ][A-Za-zÄÖÜäöüß\-]+" + LawWord + @")(?![\wäöüß])" +
        @")?")]
    private static partial Regex ReferenceRegex();

    [GeneratedRegex(@"(?<num>\d+[a-z]?)\b(?:\s*(?:Abs\.|Absatz|Absätze|Abs)\s*(?<abs>\d+[a-z]?)\b(?:\s*(?:,|und|oder|bis|sowie)\s*\d+[a-z]?\b)*)?(?:" + Qualifier + ")*")]
    private static partial Regex ItemRegex();

    [GeneratedRegex(@"^(?<ord>Erst|Zweit|Dritt|Viert|Fünft|Sechst|Siebt|Acht|Neunt|Zehnt|Elft|Zwölft|Dreizehnt|Vierzehnt)\w*\s+Buch\w*\s+Sozialgesetzbuch", RegexOptions.IgnoreCase)]
    private static partial Regex SgbBookRegex();

    [GeneratedRegex(@"\s([IVXL]+)$")]
    private static partial Regex RomanSuffixRegex();

    [GeneratedRegex(@"[^\p{L}]+")]
    private static partial Regex NonLetterRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
