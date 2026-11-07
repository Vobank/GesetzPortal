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

    /// <summary>
    /// Рабочие настройки (запущенный сайт, L2): в переключателе, меню, подвале и hreflang — только de и ru
    /// (все эти места берут языки из <see cref="VisibleLanguages"/>; проверено и вживую 03.11.2026).
    /// </summary>
    [Fact]
    public void Production_settings_show_only_german_and_russian()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var path = Path.Combine(dir.FullName, "src", "GesetzPortal.Web", "appsettings.Production.json");
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path),
            new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip });
        var codes = json.RootElement.GetProperty("Site").GetProperty("VisibleLanguages").EnumerateArray().Select(e => e.GetString()!).ToArray();
        Assert.Equal(["de", "ru"], With(codes).All.Select(l => l.Code));
    }

    /// <summary>
    /// Запущенный сайт (решения владельца 03.11.2026): консультация и темы выключены; переписывание поиска выключено —
    /// через Anthropic только после ответа юриста о передаче данных в США, gemma на сервере без видеокарты нет.
    /// </summary>
    [Fact]
    public void Production_settings_turn_off_consultation_topics_and_rewriting()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        var path = Path.Combine(dir!.FullName, "src", "GesetzPortal.Web", "appsettings.Production.json");
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path),
            new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip });
        Assert.False(json.RootElement.GetProperty("QuestionPage").GetProperty("Enabled").GetBoolean());
        Assert.False(json.RootElement.GetProperty("Topics").GetProperty("Enabled").GetBoolean());
        // Подготовка к тесту (E7) — только локально, пока владелец и юрист не проверили (Q24)
        Assert.False(json.RootElement.GetProperty("Learning").GetProperty("Enabled").GetBoolean());
        // Источник каталога — вариант 1 (Anlage 1 EinbTestV) до ответа юриста (D43)
        Assert.Equal("Anlage", json.RootElement.GetProperty("Learning").GetProperty("CatalogSource").GetString());
        // Словарь писем (E11) — черновик, только локально
        Assert.False(json.RootElement.GetProperty("Letters").GetProperty("Enabled").GetBoolean());
        // Impressum и Datenschutz — черновики с местами для личных данных, до владельца и юриста (A7)
        Assert.False(json.RootElement.GetProperty("LegalPages").GetProperty("Enabled").GetBoolean());
        // Редакционная проверка и сообщения об ошибках (D46) — только локально у владельца
        Assert.False(json.RootElement.GetProperty("Editorial").GetProperty("Enabled").GetBoolean());
        // Платные пакеты (шаг h) — только локально: тестовый банк, письма в журнал; после заключения юриста по RDG (D29)
        Assert.False(json.RootElement.GetProperty("Packages").GetProperty("Enabled").GetBoolean());
        Assert.Equal("Off", json.RootElement.GetProperty("QueryRewrite").GetProperty("Provider").GetString());
    }

    [Fact]
    public void Core_best_match_without_filter_is_unchanged() =>
        Assert.Equal("uk", SupportedLanguages.BestMatch("uk-UA,uk;q=0.9,ru;q=0.8")?.Code);
}
