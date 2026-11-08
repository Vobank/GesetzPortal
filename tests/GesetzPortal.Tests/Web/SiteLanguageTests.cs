using GesetzPortal.Core.Localization;
using GesetzPortal.Web.Localization;

namespace GesetzPortal.Tests.Web;

public class SiteCookiesTests
{
    [Theory]
    [InlineData("/ru/gesetze/bgb?gebiet=zivilrecht", "ru/gesetze/bgb?gebiet=zivilrecht")]
    [InlineData("/", "")]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("https://evil.example/", "")]
    [InlineData("//evil.example/", "")]
    [InlineData("/\evil.example/", "")]
    [InlineData("ru/gesetze", "")]
    public void Return_path_stays_on_our_site(string? returnUrl, string expected) =>
        Assert.Equal(expected, SiteCookies.LocalPath(returnUrl));

    // Задание 08.11.2026, п. 4: продолжил читать на языке страницы (переход внутри сайта) — язык выбран
    [Theory]
    [InlineData("GET", "/ru/gesetze/bgb", "http://localhost:5161/ru", null, "ru")]
    [InlineData("GET", "/de", "http://localhost:5161/ru/gesetze", null, "de")]
    [InlineData("GET", "/ru/gesetze", null, null, null)]                                   // прямой заход — ещё не выбор
    [InlineData("GET", "/ru/gesetze", "https://www.google.com/", null, null)]              // пришёл с чужого сайта
    [InlineData("GET", "/ru/gesetze", "http://localhost:5161/de", "gp_lang=de", null)]     // язык уже выбран
    [InlineData("GET", "/ru/gesetze", "http://localhost:5161/de", "gp_lang_hint=1", null)] // подсказка закрыта
    [InlineData("POST", "/ru/suchen", "http://localhost:5161/ru", null, null)]
    [InlineData("GET", "/fonts/GPSans3-Regular.woff2", "http://localhost:5161/ru", null, null)]
    [InlineData("GET", "/xx/gesetze", "http://localhost:5161/ru", null, null)]
    public void Reading_on_in_a_language_counts_as_choosing_it(string method, string path, string? referer, string? cookie, string? expected)
    {
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.Host = new Microsoft.AspNetCore.Http.HostString("localhost", 5161);
        if (referer is not null) context.Request.Headers.Referer = referer;
        if (cookie is not null) context.Request.Headers.Cookie = cookie;
        Assert.Equal(expected, SiteCookies.LanguageKeptWhileReading(context)?.Code);
    }
}

public class SiteLanguageSwitchTests
{
    private static Language L(string code) => SupportedLanguages.All.Single(l => l.Code == code);

    [Theory]
    [InlineData("ru", "de/gesetze/bgb/573", "/ru/gesetze/bgb/573")]
    [InlineData("en", "de/gesetze?gebiet=strafrecht", "/en/gesetze?gebiet=strafrecht")]
    [InlineData("uk", "", "/uk")]           // главная — главная (D12)
    [InlineData("en", "ru", "/en")]
    [InlineData("tr", "not-found", "/tr/not-found")]
    public void Switches_language_in_path(string code, string relative, string expected) =>
        Assert.Equal(expected, SiteLanguage.SwitchTo(L(code), relative));
}

/// <summary>
/// Смена языка оставляет на той же странице (D12): ссылка переключателя «/sprache/{код}?zurueck={путь}» → тот же путь
/// на другом языке, с фильтрами и вопросом поиска. Весь путь, как в Program.cs: LocalPath (защита от чужих адресов) → SwitchTo.
/// </summary>
public class LanguageSwitchKeepsPageTests
{
    private static Language L(string code) => SupportedLanguages.All.Single(l => l.Code == code);

    [Theory]
    [InlineData("/ru", "de", "/de")]
    [InlineData("/ru/gesetze", "de", "/de/gesetze")]
    [InlineData("/ru/gesetze?gebiet=arbeitsrecht&buchstabe=k&seite=2", "de", "/de/gesetze?gebiet=arbeitsrecht&buchstabe=k&seite=2")]
    [InlineData("/ru/gesetze/bgb", "en", "/en/gesetze/bgb")]
    [InlineData("/ru/gesetze/bgb/573", "de", "/de/gesetze/bgb/573")]
    [InlineData("/de/gesetze/sgb-ii/7", "ru", "/ru/gesetze/sgb-ii/7")]
    [InlineData("/ru/suche?q=%D0%B7%D0%B0%D0%BB%D0%BE%D0%B3", "de", "/de/suche?q=%D0%B7%D0%B0%D0%BB%D0%BE%D0%B3")]
    [InlineData("/ru/frage", "de", "/de/frage")]
    public void Switch_keeps_the_page(string page, string code, string expected) =>
        Assert.Equal(expected, SiteLanguage.SwitchTo(L(code), SiteCookies.LocalPath(page)));
}
