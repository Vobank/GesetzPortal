using GesetzPortal.Core.Localization;
using GesetzPortal.Web.Localization;

namespace GesetzPortal.Tests.Web;

public class VisibleLanguagesTests
{
    private static VisibleLanguages With(params string[] codes) => new(new SiteOptions { VisibleLanguages = codes });

    [Fact]
    public void Empty_setting_shows_all_twelve() => Assert.Equal(12, With().All.Count);

    [Fact]
    public void German_is_always_visible_and_order_is_kept() =>
        Assert.Equal(["de", "en", "ru"], With("ru", "en").All.Select(l => l.Code));

    [Fact]
    public void Unknown_language_is_a_startup_error() =>
        Assert.Throws<InvalidOperationException>(() => With("ru", "xx"));

    [Theory]
    [InlineData("uk-UA,uk;q=0.9,ru;q=0.8", "ru")]   // украинский скрыт — следующий по весу видимый
    [InlineData("uk-UA,uk;q=0.9", null)]
    [InlineData("en-GB,en;q=0.9", "en")]
    public void Best_match_only_among_visible(string accept, string? expected) =>
        Assert.Equal(expected, With("en", "ru").BestMatch(accept)?.Code);

    [Theory]
    [InlineData("/uk/gesetze/bgb/536", null, "/de/gesetze/bgb/536")]
    [InlineData("/uk/suche", "?q=Kaution", "/de/suche?q=Kaution")]
    [InlineData("/ru/gesetze", null, null)]          // видимый язык — без перенаправления
    [InlineData("/sprache/uk", null, null)]          // не языковой адрес
    [InlineData("/", null, null)]
    public void Hidden_language_redirects_to_german(string path, string? query, string? expected) =>
        Assert.Equal(expected, With("ru").RedirectFor(path, query));

    [Fact]
    public void Core_best_match_without_filter_is_unchanged() =>
        Assert.Equal("uk", SupportedLanguages.BestMatch("uk-UA,uk;q=0.9,ru;q=0.8")?.Code);
}
