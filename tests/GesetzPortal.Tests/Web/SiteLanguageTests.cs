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
