using GesetzPortal.Core.Localization;

namespace GesetzPortal.Web.Localization;

/// <summary>Настройки сайта, секция "Site".</summary>
public sealed class SiteOptions
{
    public const string Section = "Site";

    /// <summary>
    /// Языки, видимые посетителям (решение L2): на запущенном сайте — только проверенные переводы интерфейса.
    /// Пусто — все 12 (для разработки). Немецкий виден всегда: это язык законов и запасной язык.
    /// </summary>
    public string[] VisibleLanguages { get; set; } = [];
}

/// <summary>
/// Видимые языки сайта: переключатель, hreflang, подсказка о языке, выбор языка на главной. Адреса скрытого языка
/// («/uk/gesetze/bgb») ведут на ту же страницу по-немецки — см. <see cref="RedirectFor"/>.
/// </summary>
public sealed class VisibleLanguages
{
    public VisibleLanguages(SiteOptions options)
    {
        var unknown = options.VisibleLanguages.Where(c => !SupportedLanguages.IsSupported(c)).ToList();
        if (unknown.Count > 0)
            throw new InvalidOperationException(
                $"Site:VisibleLanguages: неизвестные языки {string.Join(", ", unknown)}. Допустимо: {string.Join(", ", SupportedLanguages.All.Select(l => l.Code))}.");

        var codes = options.VisibleLanguages.Select(c => c.Trim().ToLowerInvariant()).ToHashSet();
        All = SupportedLanguages.All
            .Where(l => codes.Count == 0 || codes.Contains(l.Code) || l == SupportedLanguages.German)
            .ToList();
    }

    /// <summary>Видимые языки в порядке <see cref="SupportedLanguages.All"/>.</summary>
    public IReadOnlyList<Language> All { get; }

    public bool IsVisible(Language language) => All.Contains(language);

    /// <summary>Лучший видимый язык по Accept-Language; null — ничего не подошло.</summary>
    public Language? BestMatch(string? acceptLanguage) => SupportedLanguages.BestMatch(acceptLanguage, All);

    /// <summary>
    /// Адрес скрытого языка → тот же адрес по-немецки ("/uk/gesetze/bgb?x=1" → "/de/gesetze/bgb?x=1");
    /// null — язык в адресе видим или адрес не начинается с языка.
    /// </summary>
    public string? RedirectFor(string path, string? query)
    {
        var language = SupportedLanguages.FromPath(path);
        if (language is null || IsVisible(language)) return null;
        return SiteLanguage.SwitchTo(SupportedLanguages.German, path.TrimStart('/') + (query ?? ""));
    }
}
