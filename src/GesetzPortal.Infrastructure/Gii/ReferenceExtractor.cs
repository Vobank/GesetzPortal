using System.Text;
using System.Text.RegularExpressions;
using GesetzPortal.Core.Laws;

namespace GesetzPortal.Infrastructure.Gii;

/// <summary>
/// Находит в тексте ссылки на нормы и определяет, на какой закон они указывают:
/// <list type="bullet">
/// <item>"§ 242 BGB", "§ 7 Abs. 2 SGB II" — по сокращению;</item>
/// <item>"§ 129b Abs. 1, des Strafgesetzbuches", "§§ 52 bis 54 der Abgabenordnung", "des Teilzeit- und Befristungsgesetzes",
///   "des Gesetzes über Ordnungswidrigkeiten" — по полному названию;</item>
/// <item>"§ 20 des Zweiten Buches Sozialgesetzbuch" — книги SGB превращаются в сокращение "SGB 2";</item>
/// <item>"§ 47 des Dritten Buches" — книга SGB без слова "Sozialgesetzbuch": название сохраняется,
///   закон определяет <c>ReferenceResolver</c> (понятно только внутри SGB);</item>
/// <item>"Artikel 4 der Verordnung (EU) 2020/1784" — внешний акт, не связывается;</item>
/// <item>"§ 573 Abs. 2" без закона — тот же закон.</item>
/// </list>
/// Закон относится ко всем номерам перечисления ("§§ 176c, 176d, 211 des Strafgesetzbuches"),
/// ко всей цепочке ссылок ("§ 721 oder § 794a der Zivilprozessordnung") и ко всем пунктам
/// каталога под заголовком "1. aus dem Strafgesetzbuch:".
/// </summary>
public static partial class ReferenceExtractor
{
    public static IReadOnlyList<GiiReference> Extract(string text)
    {
        text = ToNfc(text);
        var matches = ReferenceRegex().Matches(text);
        var kinds = new NormKind[matches.Count];
        var tails = new Tail[matches.Count];
        for (var i = 0; i < matches.Count; i++)
        {
            kinds[i] = matches[i].Groups["head"].Value.StartsWith('§') ? NormKind.Section : NormKind.Article;
            tails[i] = ResolveTail(matches[i]);
        }

        ApplyLawToChains(text, matches, kinds, tails);
        ApplyCatalogHeaders(text, matches, tails);

        var result = new List<GiiReference>();
        var seen = new HashSet<string>();
        for (var i = 0; i < matches.Count; i++)
        {
            var m = matches[i];
            var tail = tails[i];
            var raw = m.Value.Trim().TrimEnd(',');

            foreach (var item in ParseItems(m.Groups["items"].Value))
            {
                var reference = new GiiReference(raw, kinds[i], item.Number, item.Subsection,
                    tail.Abbreviation, tail.Name, tail.IsExternal, item.RangeStart);
                var key = $"{kinds[i]}|{tail.Abbreviation}|{tail.Name}|{tail.IsExternal}|{item.Number}|{item.Subsection}|{item.RangeStart}";
                if (seen.Add(key)) result.Add(reference);
            }
        }

        return result;
    }

    /// <summary>
    /// Закон следующего звена «… oder nach § 172 … des Sechsten Buches Sozialgesetzbuch» (D34, 04.11.2026): текст сразу после
    /// ссылки начинается с союза и предлога («oder nach», «und gemäß», «sowie aus»), за ними — ссылка с названным законом.
    /// Такой оборот неоднозначен («nach § 802c oder nach § 284 der Abgabenordnung» — § 802c из своей ZPO), поэтому закон
    /// возвращается только как запасной: <c>ReferenceResolver</c> берёт его, если номера нет в своём законе.
    /// </summary>
    /// <remarks>
    /// Вводные формулы постановлений (04.11.2026, вечер): закон часто назван в конце длинной цепочки — «des § 53 Absatz 1
    /// in Verbindung mit Absatz 2, mit § 53a … und mit § 53c des Berufsbildungsgesetzes». Цепочка проходится звено за звеном
    /// (до 8): связка («oder nach», «in Verbindung mit», «mit», «und des», «sowie des», «jeweils auch in Verbindung mit»),
    /// затем ссылка на § или голые «Absatz 2 Satz 1»; первая ссылка с законом даёт закон. Любое другое слово обрывает цепочку.
    /// </remarks>
    public static (string? Abbreviation, string? Name)? LawOfFollowingChain(string after)
    {
        var rest = ToNfc(after);
        for (var hop = 0; hop < 8; hop++)
        {
            var link = ConjunctionPrepositionRegex().Match(rest);
            if (!link.Success) link = EnablingLinkRegex().Match(rest);
            if (!link.Success) return null;
            rest = rest[link.Length..];
            if (BarePartsRegex().Match(rest) is { Success: true, Length: > 0 } bare)
            {
                rest = rest[bare.Length..];
                continue;
            }
            var reference = ReferenceRegex().Match(rest);
            if (!reference.Success || reference.Index != 0) return null;
            var tail = ResolveTail(reference);
            if (tail.IsExternal) return null;
            if (tail.HasLaw) return (tail.Abbreviation, tail.Name);
            rest = rest[reference.Length..];
        }
        return null;
    }

    /// <summary>Связки вводных формул: «in Verbindung mit», «mit», «und des», «sowie des», с запятой и «jeweils auch».</summary>
    [GeneratedRegex(@"^" + H + @"*,?" + H + @"*(?:jeweils" + H + @"+(?:auch" + H + @"+)?)?(?:(?:(?:und|sowie|oder|bzw\.)" + H + @"+)?(?:in" + H + @"+Verbindung" + H + @"+mit|i\." + H + @"?V\." + H + @"?m\.|mit)|und|sowie|oder|bzw\.)" + H + @"+(?:(?:des|der|den|dem)" + H + @"+)?")]
    private static partial Regex EnablingLinkRegex();

    /// <summary>Голые части нормы без «§» внутри цепочки: «Absatz 2», «Absatz 4 Satz 1 und Satz 3 Nummer 1».</summary>
    [GeneratedRegex(@"^(?:(?:Absatz|Abs\.|Satz|Nummer|Nr\.|Buchstabe|Halbsatz)" + H + @"+[0-9]+[a-z]?(?:" + H + @"+(?:bis|und)" + H + @"+(?=[0-9]))?" + H + @"*)+(?=[,\s]|$)")]
    private static partial Regex BarePartsRegex();

    [GeneratedRegex(@"^" + H + "*(?:und/oder|und|oder|sowie|bzw\\.|beziehungsweise)" + H + "+(?:nach|gemäß|aus)" + H + "+(?:(?:des|der|den|dem|die)" + H + "+)?")]
    private static partial Regex ConjunctionPrepositionRegex();

    /// <summary>
    /// Номер книги SGB из названия без слова "Sozialgesetzbuch": "Dritten Buches" → 3.
    /// null — это не название книги.
    /// </summary>
    public static int? SgbBookNumber(string name)
    {
        var m = BookNameRegex().Match(name.Trim());
        return m.Success && SgbOrdinals.TryGetValue(m.Groups["ord"].Value.ToLowerInvariant(), out var book) ? book : null;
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
        var words = NonLetterRegex().Split(ToNfc(name).ToLowerInvariant())
            .Where(w => w.Length > 0)
            .Select(StripCaseEnding);
        return string.Join(" ", words);
    }

    /// <summary>
    /// Буквы с умляутом в некоторых файлах записаны двумя символами ("u" + U+0308).
    /// Приводим к обычной записи, иначе названия и поиск не совпадают.
    /// </summary>
    internal static string ToNfc(string value) =>
        value.IsNormalized(NormalizationForm.FormC) ? value : value.Normalize(NormalizationForm.FormC);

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

    /// <summary>Закон, на который указывает ссылка. Пустой — закон не назван (тот же закон).</summary>
    private readonly record struct Tail(string? Abbreviation, string? Name, bool IsExternal)
    {
        public bool HasLaw => Abbreviation is not null || Name is not null || IsExternal;
    }

    private static Tail ResolveTail(Match m)
    {
        if (m.Groups["external"].Success) return new(EuActAbbreviation(m), null, true);
        if (m.Groups["law"].Success) return new(m.Groups["law"].Value, null, false);
        if (m.Groups["book"].Success) return new(null, WhitespaceRegex().Replace(m.Groups["book"].Value, " "), false);
        if (m.Groups["name"].Success) return FromName(m.Groups["name"].Value);
        return default;
    }

    /// <summary>
    /// Сокращение регламента ЕС, как у закона, загруженного с EUR-Lex (D45): «VO (EU) 2024/1348», «DVO (EU) 2019/1234»,
    /// «Delegierte VO (EU) 2019/…», «VO (EG) 883/2004», директива нового образца — «RL (EU) 2024/1346»; директивы старого
    /// образца («Richtlinie 2013/33/EU») и решения — null.
    /// </summary>
    private static string? EuActAbbreviation(Match m)
    {
        if (!m.Groups["act"].Success) return null;
        var type = m.Groups["acttype"].Value switch
        {
            "Verordnung" when m.Groups["delegated"].Success => "Delegierte VO",
            "Verordnung" => "VO",
            "Durchführungsverordnung" => "DVO",
            "Richtlinie" => "RL",
            _ => null,
        };
        return type is null ? null : $"{type} ({m.Groups["org"].Value}) {m.Groups["act"].Value}";
    }

    private static Tail FromName(string rawName)
    {
        var name = WhitespaceRegex().Replace(rawName, " ").Trim();
        var sgb = SgbBookRegex().Match(name);
        if (sgb.Success && SgbOrdinals.TryGetValue(sgb.Groups["ord"].Value.ToLowerInvariant(), out var book))
            return new($"SGB {book}", null, false);
        return new(null, name, false);
    }

    /// <summary>
    /// "§ 721 oder § 794a der Zivilprozessordnung", "§ 330 Abs. 2, § 330a Abs. 1 des Strafgesetzbuches",
    /// "§ 69 Absatz 2 … sowie die §§ 70 und 70a des Asylgesetzes": закон, названный в конце цепочки,
    /// относится ко всем её звеньям. Цепочка — ссылки, между которыми только запятая, союз
    /// и, может быть, артикль; любое другое слово ("nach", "dieses Gesetzes") её обрывает.
    /// </summary>
    private static void ApplyLawToChains(string text, MatchCollection matches, NormKind[] kinds, Tail[] tails)
    {
        for (var i = matches.Count - 2; i >= 0; i--)
        {
            if (tails[i].HasLaw || !tails[i + 1].HasLaw) continue;

            var gapStart = matches[i].Index + matches[i].Length;
            var gap = text[gapStart..matches[i + 1].Index];
            if (!ChainGapRegex().IsMatch(gap)) continue;

            // Акт ЕС в конце цепочки не делает внешним параграф: "§ 5 und Artikel 3 der Verordnung (EU) …"
            if (tails[i + 1].IsExternal && kinds[i] == NormKind.Section) continue;

            tails[i] = tails[i + 1];
        }
    }

    /// <summary>
    /// Каталоги преступлений и т. п.: "1. aus dem Strafgesetzbuch:⏎a) … nach den §§ 80a bis 82 …⏎
    /// 2. aus der Abgabenordnung: …". Закон из заголовка относится к ссылкам без закона до следующего
    /// пункта верхнего уровня ("2. …"). "aus diesem Gesetz:" — собственный закон.
    /// </summary>
    private static void ApplyCatalogHeaders(string text, MatchCollection matches, Tail[] tails)
    {
        foreach (Match header in CatalogHeaderRegex().Matches(text))
        {
            if (header.Groups["own"].Success) continue;

            var tail = FromName(header.Groups["name"].Value);
            var start = header.Index;
            var next = TopLevelItemRegex().Match(text, header.Index + header.Length);
            var end = next.Success ? next.Index : text.Length;

            for (var i = 0; i < matches.Count; i++)
            {
                if (matches[i].Index >= start && matches[i].Index < end && !tails[i].HasLaw)
                    tails[i] = tail;
            }
        }
    }

    /// <summary>
    /// Номера из перечисления. Если между двумя номерами только "bis" ("§§ 535 bis 548"),
    /// второй — конец диапазона: у него <c>RangeStart</c> = первый номер. Нормы между концами
    /// добавляет <c>ReferenceResolver</c> по порядку норм в законе.
    /// </summary>
    private static IEnumerable<(string Number, string? Subsection, string? RangeStart)> ParseItems(string items)
    {
        Match? previous = null;
        foreach (Match item in ItemRegex().Matches(items))
        {
            var number = item.Groups["num"].Value.ToLowerInvariant();
            var subsection = item.Groups["abs"].Success ? item.Groups["abs"].Value.ToLowerInvariant() : null;

            string? rangeStart = null;
            if (previous is not null)
            {
                var between = items.AsSpan(previous.Index + previous.Length, item.Index - previous.Index - previous.Length).Trim();
                if (between.SequenceEqual("bis")) rangeStart = previous.Groups["num"].Value.ToLowerInvariant();
            }

            yield return (number, subsection, rangeStart);
            previous = item;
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

    // Пробел без перевода строки: ссылка не продолжается на следующий пункт списка
    // ("§§ 332 und 334,⏎2. aus der Abgabenordnung" — "2" не номер нормы).
    private const string H = @"[^\S\n]";

    private const string Num = @"\d+[a-z]?\b";
    private const string NumList = Num + "(?:" + H + "*(?:,|und|oder|bis|sowie)" + H + "*" + Num + ")*";

    // Уточнение: "Abs. 1", "Satz 2", "Nr. 3", "Buchstabe a" … Перечисления внутри уточнений
    // ("Satz 1 und 2", "Nr. 1 bis 3") относятся к уточнению, а не считаются новыми нормами.
    private const string QualifierCore =
        @"(?:(?:Abs\.|Absatz|Absätze|Abs)" + H + "*" + NumList +
        @"|(?:Unterabsatz|Unterabs\.|UAbs\.)" + H + "*" + NumList +
        @"|(?:Satz|Sätze|S\.)" + H + "*" + NumList +
        @"|(?:Halbsatz|Halbs\.)" + H + @"*\d+\b" +
        @"|(?:Nummern|Nummer|Nr\.)" + H + "*" + NumList +
        @"|(?:Buchstaben|Buchstabe|Buchst\.)" + H + @"*[a-z]\b(?:" + H + "*(?:,|und|oder|bis)" + H + @"*[a-z]\b)*" +
        @"|(?:Alternative|Alt\.|Variante|Var\.)" + H + @"*\d+\b)";

    private const string Qualifier = H + "*" + QualifierCore;

    // Уточнение той же нормы после союза или запятой: "Absatz 3 Satz 1 und Absatz 3a",
    // "Nr. 7 oder Nr. 11", "Abs. 1 Satz 1, Abs. 2", "Nummer 1, sowie Absatz 2 und 3"
    private const string ContinuedQualifier =
        "(?:(?:" + H + "*,)?" + H + @"*(?:und|oder|sowie|bzw\.)|" + H + "*,)" + Qualifier;

    // "Nummer 1, auch in Verbindung mit Absatz 6, sowie …" — та же норма
    private const string InConnection =
        ",?" + H + "*(?:auch" + H + "+|jeweils" + H + "+)?in" + H + "+Verbindung" + H + "+mit" + Qualifier + "(?:" + Qualifier + ")*";

    // Номер нормы с уточнениями: "129b Abs. 1 Satz 2 Nr. 3 Buchstabe a", "52 ff."
    private const string Item = Num + "(?:" + H + @"*ff?\.)?" + "(?:" + Qualifier + "|" + ContinuedQualifier + "|" + InConnection + ")*";

    // Окончание названия закона: Strafgesetzbuch(es), Aufenthaltsgesetz(es), Abgabenordnung, Abkommen(s) …
    private const string LawWord =
        @"(?:[Gg]esetzbuch(?:es|s|e)?|[Gg]esetz(?:es|s)?|[Oo]rdnung|[Aa]bkommens?|[Üü]bereinkommens?|[Vv]ertrag(?:es|s)?|[Kk]onvention)";

    // Составное слово, оканчивающееся названием: "Grundstoffüberwachungsgesetzes",
    // "Neue-psychoaktive-Stoffe-Gesetzes", "eID-Karte-Gesetzes" (со строчной буквы — только с дефисом)
    private const string CompoundLawWord = @"(?:[a-zäöü][A-Za-z]*-)?(?=[A-ZÄÖÜ])[A-Za-zÄÖÜäöüß\-]*?" + LawWord;

    private const string BookOrdinal =
        "(?:Ersten|Zweiten|Dritten|Vierten|Fünften|Sechsten|Siebten|Achten|Neunten|Zehnten|Elften|Zwölften|Dreizehnten|Vierzehnten)";

    [GeneratedRegex(
        @"(?<head>§§?|\bArt\.|\bArtikel[n]?\b)" + H + "*" +
        @"(?<items>" + Item + "(?:" + H + @"*(?:,|und|oder|bis|sowie|bzw\.)" + H + "*" + Item + ")*)" +
        "(?:" +
            // Регламент, директива, решение ЕС: внешний акт
            // С номером регламента («(EU) 2024/1348», «(EG) Nr. 883/2004») — номер сохраняется (D45): если акт загружен с
            // EUR-Lex, ReferenceResolver связывает ссылку с его статьёй
            "(?<external>,?" + H + "+(?:der|des)" + H + "+(?<delegated>Delegierten" + H + "+)?(?<acttype>Durchführungsverordnung|Verordnung|Durchführungsrichtlinie|Richtlinie|Beschlusses|Beschluss|Rahmenbeschlusses)" + H + @"*(?:\((?<org>EU|EG|EWG|Euratom)\)(?:" + H + @"+(?:Nr\." + H + @"*)?(?<act>\d+/\d+)(?![/\d]))?|\d+/\d+/(?:EU|EG|EWG)|Nr\.))" +
            // Книга SGB без слова "Sozialgesetzbuch": "des Dritten Buches"
            "|" + H + "+des" + H + "+(?<book>" + BookOrdinal + H + @"+Buch(?:es|s)?)(?!" + H + @"+Sozialgesetzbuch)(?![\wäöüß])" +
            // Название вида «Gesetz über …»: "des Gesetzes über Ordnungswidrigkeiten", "der Verordnung über die Arbeitszeit …",
            // "des Gesetzes gegen Wettbewerbsbeschränkungen". Слова берутся до знака препинания или цифры (до 12);
            // где кончается название, решает ReferenceResolver — по самому длинному началу, совпавшему с законом в базе
            "|,?" + H + "+(?:des|der)" + H + "+(?<name>(?:Gesetz(?:es)?|Verordnung)" + H + "+(?:über|zur|zum|gegen|betreffend|für|zu)" + H + @"+\p{L}[\p{L}\-]*(?:" + H + @"+\p{L}[\p{L}\-]*){0,11})(?![\wäöüß])" +
            // Полное название с артиклем: "des Bürgerlichen Gesetzbuchs", "der Abgabenordnung",
            // "des Bundeselterngeld- und Elternzeitgesetzes" (слово с дефисом и «und»/«oder»)
            "|,?" + H + "+(?:des|der)" + H + "+(?<name>(?:[A-ZÄÖÜ][a-zäöüß]+(?:-" + H + "+(?:und|oder)" + H + "+|" + H + "+)){0,3}" + CompoundLawWord + @"(?:/EU)?)(?![\wäöüß])" +
            // Сокращение: "BGB", "SGB II", "FreizügG/EU" — целиком, без обрезки на дефисе
            "|" + H + @"+(?<law>[A-ZÄÖÜ][A-Za-zÄÖÜäöü\-]*[A-ZÄÖÜ](?:/[A-Z]+)?(?:" + H + @"(?:[IVXL]+|\d+)\b)?)(?![\wäöüß\-])" +
            // Название без артикля, одним словом: "Altersvorsorgeverträge-Zertifizierungsgesetz"
            "|" + H + @"+(?<name>[A-ZÄÖÜ][A-Za-zÄÖÜäöüß\-]+" + LawWord + @")(?![\wäöüß])" +
        ")?")]
    private static partial Regex ReferenceRegex();

    [GeneratedRegex(@"(?<num>\d+[a-z]?)\b(?:" + H + @"*ff?\.)?(?:" + H + @"*(?:Abs\.|Absatz|Absätze|Abs)" + H + @"*(?<abs>\d+[a-z]?)\b(?:" + H + "*(?:,|und|oder|bis|sowie)" + H + @"*\d+[a-z]?\b)*)?(?:" + Qualifier + "|" + ContinuedQualifier + "|" + InConnection + ")*")]
    private static partial Regex ItemRegex();

    // Между звеньями цепочки: только запятая, союз и артикль
    [GeneratedRegex(@"^" + H + "*(?:," + H + "*)?(?:(?:und/oder|und|oder|sowie|bzw\\.|beziehungsweise)" + H + "+)?(?:(?:des|der|den|dem|die)" + H + "+)?$")]
    private static partial Regex ChainGapRegex();

    // Заголовок каталога: "1. aus dem Strafgesetzbuch:", "3. aus dem Gesetz über die Kontrolle von Kriegswaffen:",
    // "9. aus dem Gesetz über Urheberrecht und verwandte Schutzrechte Straftaten nach …", "1. aus diesem Gesetz:"
    [GeneratedRegex(@"(?m)^\d+[a-z]?\." + H + "+aus" + H + "+(?:(?<own>diese[mr])" + H + @"+\S+|(?:dem|der)" + H + @"+(?<name>[^\n:]*?(?:[Gg]esetz|[Gg]esetzbuch|[Oo]rdnung)[^\n:]*?)(?=:|" + H + @"+Straftaten\b|" + H + "*$))")]
    private static partial Regex CatalogHeaderRegex();

    // Пункт верхнего уровня каталога: "2. …" с начала строки
    [GeneratedRegex(@"(?m)^\d+[a-z]?\." + H)]
    private static partial Regex TopLevelItemRegex();

    [GeneratedRegex(@"^(?<ord>Erst|Zweit|Dritt|Viert|Fünft|Sechst|Siebt|Acht|Neunt|Zehnt|Elft|Zwölft|Dreizehnt|Vierzehnt)\w*\s+Buch\w*\s+Sozialgesetzbuch", RegexOptions.IgnoreCase)]
    private static partial Regex SgbBookRegex();

    [GeneratedRegex(@"^(?<ord>Erst|Zweit|Dritt|Viert|Fünft|Sechst|Siebt|Acht|Neunt|Zehnt|Elft|Zwölft|Dreizehnt|Vierzehnt)\w*\s+Buch(?:es|s)?$", RegexOptions.IgnoreCase)]
    private static partial Regex BookNameRegex();

    [GeneratedRegex(@"\s([IVXL]+)$")]
    private static partial Regex RomanSuffixRegex();

    [GeneratedRegex(@"[^\p{L}]+")]
    private static partial Regex NonLetterRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
