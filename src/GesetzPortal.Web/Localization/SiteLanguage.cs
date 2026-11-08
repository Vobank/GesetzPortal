using System.Globalization;
using System.Resources;
using GesetzPortal.Core.Laws;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure.Reading;

namespace GesetzPortal.Web.Localization;

/// <summary>Язык текущей страницы и адреса на других языках.</summary>
public static class SiteLanguage
{
    private static readonly ResourceManager Resources =
        new("GesetzPortal.Web.Resources.SharedResource", typeof(SharedResource).Assembly);

    /// <summary>Язык текущего запроса (его выставляет <see cref="PathCultureProvider"/>).</summary>
    public static Language Current =>
        SupportedLanguages.TryGet(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, out var l) ? l : SupportedLanguages.German;

    /// <summary>
    /// Тот же адрес на другом языке: "ru/gesetze/bgb" → "en/gesetze/bgb"; главная "ru" → "en" (D12: смена языка
    /// оставляет человека на той же странице).
    /// <paramref name="relativePath"/> — путь без ведущей косой черты (как у NavigationManager.ToBaseRelativePath).
    /// </summary>
    public static string SwitchTo(Language language, string relativePath)
    {
        var path = relativePath.Split('#')[0];
        var queryStart = path.IndexOf('?');
        var query = queryStart >= 0 ? path[queryStart..] : "";
        if (queryStart >= 0) path = path[..queryStart];

        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (segments.Count > 0 && SupportedLanguages.IsSupported(segments[0])) segments[0] = language.Code;
        else segments.Insert(0, language.Code);

        return "/" + string.Join('/', segments) + query;
    }

    /// <summary>
    /// Название закона на языке интерфейса («Гражданский кодекс») — есть для 12 основных законов главной (LawName_…);
    /// null — нет, показывается немецкое название.
    /// </summary>
    public static string? LawName(string lawSlug)
    {
        var name = Resources.GetString("LawName_" + lawSlug.Replace('-', '_'), CultureInfo.CurrentUICulture);
        return string.IsNullOrEmpty(name) ? null : name;
    }

    /// <summary>Строка интерфейса именно на этом языке; null — перевода на этот язык нет.</summary>
    public static string? ExactString(string key, Language language)
    {
        var set = Resources.GetResourceSet(
            language == SupportedLanguages.German ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(language.Code),
            createIfNotExists: true, tryParents: false);
        var value = set?.GetString(key);
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    /// <summary>Дата по Берлину в формате языка страницы: "01.11.2026", "11/1/2026".</summary>
    public static string BerlinDate(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, Berlin).ToString("d", CultureInfo.CurrentCulture);

    /// <summary>
    /// Число со словом в нужной форме (дизайн A, 09.11.2026): формы через «|» в строке интерфейса, «{0}» — число с
    /// разделителем тысяч по языку страницы. Славянские языки (ru, uk, pl, hr) — три формы: «1 закон», «3 закона», «5 законов»;
    /// остальные — две (одно / много); одна форма — для всех чисел.
    /// </summary>
    public static string Plural(int n, string forms) => Plural(n, forms, CultureInfo.CurrentUICulture);

    public static string Plural(int n, string forms, CultureInfo culture)
    {
        var parts = forms.Split('|');
        var lang = culture.TwoLetterISOLanguageName;
        var index = parts.Length switch
        {
            1 => 0,
            2 => n == 1 ? 0 : 1,
            _ => lang switch
            {
                // польский: «1 ustawa», «2–4 ustawy», «5 ustaw» (и 12–14, и 22–24 → вторая форма только без «1x»)
                "pl" => n == 1 ? 0 : n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14 ? 1 : 2,
                _ => n % 10 == 1 && n % 100 != 11 ? 0 : n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14 ? 1 : 2,
            },
        };
        return string.Format(culture, parts[Math.Min(index, parts.Length - 1)], n.ToString("N0", culture));
    }

    public static string AreaKey(LegalArea area) => $"Area_{area}";

    /// <summary>Отрасль в адресе: "?gebiet=zivilrecht".</summary>
    public static string AreaSlug(LegalArea area) => area switch
    {
        LegalArea.Constitutional => "verfassungsrecht",
        LegalArea.Civil => "zivilrecht",
        LegalArea.Commercial => "handelsrecht",
        LegalArea.Labour => "arbeitsrecht",
        LegalArea.Criminal => "strafrecht",
        LegalArea.Administrative => "verwaltungsrecht",
        LegalArea.Migration => "migrationsrecht",
        LegalArea.Social => "sozialrecht",
        LegalArea.Tax => "steuerrecht",
        LegalArea.Procedure => "verfahrensrecht",
        LegalArea.Finance => "finanzen",
        LegalArea.Economy => "wirtschaft",
        LegalArea.Transport => "verkehr",
        LegalArea.Environment => "umwelt",
        LegalArea.Health => "gesundheit",
        LegalArea.Education => "bildung",
        LegalArea.Defence => "verteidigung",
        _ => "sonstige",
    };

    public static LegalArea? AreaFromSlug(string? slug) =>
        string.IsNullOrEmpty(slug) ? null : Enum.GetValues<LegalArea>().Cast<LegalArea?>().FirstOrDefault(a => AreaSlug(a!.Value) == slug);

    public static string KindKey(LawKind kind) => $"Kind_{kind}";

    /// <summary>Вид акта в адресе: "?art=verordnung".</summary>
    public static string KindSlug(LawKind kind) => kind switch
    {
        LawKind.Law => "gesetz",
        LawKind.Ordinance => "verordnung",
        _ => "sonstige",
    };

    public static LawKind? KindFromSlug(string? slug) =>
        string.IsNullOrEmpty(slug) ? null : Enum.GetValues<LawKind>().Cast<LawKind?>().FirstOrDefault(k => KindSlug(k!.Value) == slug);

    /// <summary>Буква в адресе: "?buchstabe=a"; не буква («1. BImSchV», «§77…») — "0".</summary>
    public static string LetterSlug(char letter) => letter == LawDirectory.OtherLetter ? "0" : char.ToLowerInvariant(letter).ToString();

    public static char? LetterFromSlug(string? slug) => slug switch
    {
        null or "" => null,
        "0" => LawDirectory.OtherLetter,
        [var c] when char.ToUpperInvariant(c) is >= 'A' and <= 'Z' => char.ToUpperInvariant(c),
        _ => null,
    };

    /// <summary>Буква для показа: "A", для не букв — "0–9".</summary>
    public static string LetterLabel(char letter) => letter == LawDirectory.OtherLetter ? "0–9" : letter.ToString();

    /// <summary>
    /// Адрес списка законов с фильтрами (Q17): пустые не пишутся, порядок постоянный —
    /// "/de/gesetze?q=…&amp;gebiet=…&amp;art=…&amp;buchstabe=…&amp;seite=…".
    /// </summary>
    public static string LawListUrl(string lang, string? query = null, LegalArea? area = null, LawKind? kind = null,
        char? letter = null, int page = 1)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(query)) parts.Add("q=" + Uri.EscapeDataString(query.Trim()));
        if (area is { } a) parts.Add("gebiet=" + AreaSlug(a));
        if (kind is { } k) parts.Add("art=" + KindSlug(k));
        if (letter is { } l) parts.Add("buchstabe=" + LetterSlug(l));
        if (page > 1) parts.Add("seite=" + page.ToString(CultureInfo.InvariantCulture));
        return $"/{lang}/gesetze" + (parts.Count > 0 ? "?" + string.Join('&', parts) : "");
    }

    /// <summary>Порядок отраслей в списке (Q18): от государства и общих отраслей к специальным, «прочее» — в конце.</summary>
    public static readonly IReadOnlyList<LegalArea> AreaOrder =
    [
        LegalArea.Constitutional, LegalArea.Administrative, LegalArea.Procedure, LegalArea.Civil, LegalArea.Commercial,
        LegalArea.Labour, LegalArea.Social, LegalArea.Tax, LegalArea.Finance, LegalArea.Criminal, LegalArea.Migration,
        LegalArea.Economy, LegalArea.Transport, LegalArea.Environment, LegalArea.Health, LegalArea.Education,
        LegalArea.Defence, LegalArea.Unclassified,
    ];
}
