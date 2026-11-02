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
