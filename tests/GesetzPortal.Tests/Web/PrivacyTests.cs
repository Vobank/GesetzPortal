using GesetzPortal.Infrastructure.Search;
using GesetzPortal.Web.Consultation;
using Microsoft.Extensions.Caching.Memory;

namespace GesetzPortal.Tests.Web;

/// <summary>
/// Решения владельца 03.11.2026 по предварительной правовой оценке: поиск по короткой ссылке (D24), «Сообщить об ошибке»
/// без личных данных (D27), «паспорта» норм для поиска (S14a).
/// </summary>
public class PrivacyTests
{
    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static SearchQueryStore Store() => new(new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 }));

    [Fact]
    public void Search_question_is_kept_under_a_random_short_id()
    {
        var store = Store();
        var id = store.Add("  Хозяин хочет меня выселить  ");
        Assert.Matches("^[A-Za-z0-9_-]{12}$", id);
        Assert.DoesNotContain("выселить", id);
        Assert.True(store.TryGet(id, out var question));
        Assert.Equal("Хозяин хочет меня выселить", question);
        Assert.NotEqual(id, store.Add("Хозяин хочет меня выселить"));   // каждый раз новый номер
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unbekannt123")]
    [InlineData("0123456789012345678901234567890123456789")]
    public void Unknown_or_expired_id_gives_nothing(string? id) => Assert.False(Store().TryGet(id, out _));

    [Fact]
    public void Long_question_is_cut_to_the_form_limit()
    {
        var store = Store();
        Assert.True(store.TryGet(store.Add(new string('a', 900)), out var question));
        Assert.Equal(SearchQueryStore.MaxLength, question.Length);
    }

    [Theory]
    [InlineData("/ru/gesetze/bgb/573", "/ru/gesetze/bgb/573")]
    [InlineData("/ru/suche?q=Mein Vermieter", "/ru/suche")]          // параметры (вопрос) не сохраняются
    [InlineData("/ru/themen/wohnen#help", "/ru/themen/wohnen")]
    [InlineData("https://example.org/x", "")]                          // только свой сайт
    [InlineData("//example.org/x", "")]
    [InlineData(null, "")]
    public void Error_report_keeps_only_the_page_path(string? path, string expected) =>
        Assert.Equal(expected, ErrorReports.PathOnly(path));

    [Fact]
    public void Error_report_link_has_no_query_of_the_page() =>
        Assert.Equal("/ru/fehler?seite=%2Fru%2Fsuche", ErrorReports.LinkFor("ru", "/ru/suche?q=секрет"));

    [Fact]
    public void Error_reports_are_limited_for_the_whole_site_without_ip()
    {
        var time = new ManualTime { Now = DateTimeOffset.Parse("2026-11-03T20:00:00Z") };
        var limiter = new ErrorReportLimiter(time);
        for (var i = 0; i < ErrorReportLimiter.MaxPerWindow; i++) Assert.True(limiter.TryAcquire());
        Assert.False(limiter.TryAcquire());
        time.Now += ErrorReportLimiter.Window + TimeSpan.FromSeconds(1);
        Assert.True(limiter.TryAcquire());
    }

    [Theory]
    [InlineData("Гражданское уложение", "Договор найма жилого помещения", "Ординарное расторжение наймодателем",
        "Гражданское уложение › Договор найма жилого помещения › Ординарное расторжение наймодателем")]
    [InlineData(null, "", "Залог", "Залог")]
    [InlineData("Закон о защите от увольнения", null, " Социально необоснованное увольнение ", "Закон о защите от увольнения › Социально необоснованное увольнение")]
    [InlineData("Социальный кодекс (SGB) Двенадцатая книга (XII) – Социальная помощь – (статья 1 Закона от 27 декабря 2003 года, BGBl. I S. 3022)", "Право на пособия", "Получатели пособий",
        "Социальный кодекс (SGB) Двенадцатая книга (XII) – Социальная помощь – › Право на пособия › Получатели пособий")]   // служебная приписка убрана, (SGB) и (XII) остаются
    public void Norm_passport_joins_law_section_and_title(string? law, string? section, string title, string expected) =>
        Assert.Equal(expected, TranslatedTitleIndexer.TextFor(law, section, title));
}
