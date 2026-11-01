using System.Globalization;
using System.Resources;
using GesetzPortal.Core.Laws;
using GesetzPortal.Core.Localization;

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
    /// Тот же адрес на другом языке: "ru/gesetze/bgb" → "en/gesetze/bgb".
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
        if (segments.Count == 1) segments.Add("gesetze");

        return "/" + string.Join('/', segments) + query;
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
        _ => "sonstige",
    };

    public static LegalArea? AreaFromSlug(string? slug) =>
        string.IsNullOrEmpty(slug) ? null : Enum.GetValues<LegalArea>().Cast<LegalArea?>().FirstOrDefault(a => AreaSlug(a!.Value) == slug);

    /// <summary>Порядок отраслей в списке: сначала основные.</summary>
    public static readonly IReadOnlyList<LegalArea> AreaOrder =
    [
        LegalArea.Constitutional, LegalArea.Civil, LegalArea.Commercial, LegalArea.Labour,
        LegalArea.Criminal, LegalArea.Administrative, LegalArea.Migration, LegalArea.Social,
        LegalArea.Tax, LegalArea.Procedure, LegalArea.Unclassified,
    ];
}
