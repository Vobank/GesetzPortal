using System.Globalization;
using GesetzPortal.Core.Laws;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>Фильтры списка законов (решение Q17): адрес <c>/de/gesetze?q=…&amp;gebiet=…&amp;art=…&amp;buchstabe=…&amp;seite=…</c>.</summary>
/// <param name="Query">Название или сокращение закона.</param>
/// <param name="Letter">Первая буква сокращения: 'A'–'Z' или <see cref="LawDirectory.OtherLetter"/> (цифры, «§»).</param>
/// <param name="Page">Страница, с 1.</param>
public sealed record LawDirectoryFilter(string? Query = null, LegalArea? Area = null, LawKind? Kind = null, char? Letter = null, int Page = 1)
{
    public bool IsEmpty => string.IsNullOrWhiteSpace(Query) && Area is null && Kind is null && Letter is null;
}

public sealed record LawDirectoryEntry(string Slug, string Abbreviation, string Title, LawKind Kind, LegalArea Area);

/// <summary>Страница списка законов: строки и числа для алфавита, видов актов и отраслей при текущих фильтрах.</summary>
/// <param name="Total">Сколько законов подходит под фильтры (на всех страницах).</param>
/// <param name="Letters">Буквы алфавита с числом законов (без учёта выбранной буквы).</param>
/// <param name="Kinds">Виды актов с числом (без учёта выбранного вида).</param>
/// <param name="Areas">Отрасли с числом (без учёта выбранной отрасли).</param>
/// <param name="MainLaws">Главные законы — только на странице без фильтров.</param>
public sealed record LawDirectoryPage(
    IReadOnlyList<LawDirectoryEntry> Laws,
    int Total,
    int Page,
    int PageCount,
    IReadOnlyList<(char Letter, int Count)> Letters,
    IReadOnlyDictionary<LawKind, int> Kinds,
    IReadOnlyDictionary<LegalArea, int> Areas,
    IReadOnlyList<LawDirectoryEntry> MainLaws);

/// <summary>
/// Правила списка законов без базы данных: буква алфавита, совпадение запроса с сокращением, порядок найденного.
/// Поиск по названию (решение Q17): сокращение целиком («bgb», «SGB II») — первым, начало сокращения («aufenth») — следом,
/// затем похожесть названия (pg_trgm, опечатки) с поправкой на «вес» закона (<see cref="Core.Laws.Law.CitingLawCount"/>).
/// </summary>
public static class LawDirectory
{
    public const int PageSize = 50;

    /// <summary>«Буква» для сокращений, которые начинаются не с латинской буквы: «1. BImSchV», «§77Abs3/…».</summary>
    public const char OtherLetter = '#';

    /// <summary>Насколько «вес» закона поднимает его среди похожих названий (к похожести 0–1).</summary>
    public const double ImportanceBonus = 0.3;

    /// <summary>Добавка к похожести, если запрос целиком входит в название («Mindestlohn» в «Mindestlohngesetz»).</summary>
    public const double SubstringBonus = 0.1;

    /// <summary>
    /// Оценка «явного» совпадения для страницы поиска: сокращение целиком или его начало, либо название, в котором запрос
    /// есть целиком и почти без опечаток (похожесть ≥ 0,9 + <see cref="SubstringBonus"/>).
    /// </summary>
    public const double StrongMatch = 1.0;

    private static readonly StringComparer GermanOrder = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), true);

    public static IComparer<string> AbbreviationOrder => GermanOrder;

    /// <summary>Буква алфавита для сокращения: умлауты — к своей букве (Ä → A), не буква — <see cref="OtherLetter"/>.</summary>
    public static char LetterOf(string abbreviation)
    {
        var first = abbreviation.TrimStart().FirstOrDefault();
        var c = char.ToUpperInvariant(first switch { 'ä' or 'Ä' => 'A', 'ö' or 'Ö' => 'O', 'ü' or 'Ü' => 'U', _ => first });
        return c is >= 'A' and <= 'Z' ? c : OtherLetter;
    }

    /// <summary>Сокращение для сравнения: без регистра, пробелов, точек и дефисов («SGB II» = «sgbii», «FreizügG/EU»).</summary>
    public static string NormalizeAbbreviation(string s)
    {
        Span<char> buffer = stackalloc char[s.Length];
        var n = 0;
        foreach (var ch in s)
            if (!char.IsWhiteSpace(ch) && ch is not ('.' or '-' or '_')) buffer[n++] = char.ToLowerInvariant(ch);
        return new string(buffer[..n]);
    }

    /// <summary>
    /// Насколько запрос совпадает с сокращениями закона: 2 — целиком, 1 — начало сокращения (от 2 знаков), 0 — нет.
    /// Сравниваются сокращение для показа («SGB II»), юридическое («SGB 2», «AufenthG 2004») и официальное.
    /// </summary>
    public static int AbbreviationMatch(string query, IEnumerable<string?> abbreviations)
    {
        var q = NormalizeAbbreviation(query);
        if (q.Length == 0) return 0;
        var best = 0;
        foreach (var a in abbreviations)
        {
            if (string.IsNullOrEmpty(a)) continue;
            var n = NormalizeAbbreviation(a);
            if (n == q) return 2;
            if (q.Length >= 2 && n.StartsWith(q, StringComparison.Ordinal)) best = 1;
        }
        return best;
    }

    /// <summary>
    /// Оценка закона для запроса: совпадение сокращения (целые числа — выше любой похожести названия)
    /// + похожесть названия + <see cref="SubstringBonus"/> + <see cref="ImportanceBonus"/> × доля «веса». null — не подходит.
    /// </summary>
    public static double? Score(int abbreviationMatch, double? titleSimilarity, bool containsQuery, int citingLawCount)
    {
        if (abbreviationMatch == 0 && titleSimilarity is null && !containsQuery) return null;
        var importance = Search.LawImportance.Factor(citingLawCount, 1) - 1;
        return abbreviationMatch * 10 + (titleSimilarity ?? 0) + (containsQuery ? SubstringBonus : 0) + ImportanceBonus * importance;
    }

    /// <summary>Номер страницы в допустимых пределах и число страниц.</summary>
    public static (int Page, int PageCount) Paging(int total, int requestedPage)
    {
        var pageCount = Math.Max(1, (total + PageSize - 1) / PageSize);
        return (Math.Clamp(requestedPage, 1, pageCount), pageCount);
    }
}
