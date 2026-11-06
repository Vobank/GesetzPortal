using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Tests.Search;

/// <summary>Паспорта норм без заголовка (S16, 06.11.2026): StAG, VwGO, SGG, GG — в официальном тексте заголовков нет.</summary>
public class PassportTitleTests
{
    [Fact]
    public void Translated_title_wins() =>
        Assert.Equal("Обычное расторжение", TranslatedTitleIndexer.TitleFor("Обычное расторжение", "Ordentliche Kündigung", "Раздел", "§ 573", true, "своё"));

    [Fact]
    public void Untitled_core_norm_without_section_gets_designation() =>
        // StAG: ни заголовков, ни разделов — раньше паспорта не было вовсе
        Assert.Equal("§ 10", TranslatedTitleIndexer.TitleFor(null, null, null, "§ 10", isCoreLaw: true));

    [Fact]
    public void Untitled_norm_outside_core_without_section_stays_without_passport() =>
        // ~11 тыс. таких норм в мелких постановлениях: паспорт из одного названия закона — шум
        Assert.Null(TranslatedTitleIndexer.TitleFor(null, null, null, "§ 3", isCoreLaw: false));

    [Fact]
    public void Own_title_is_used_for_untitled_norm_in_any_law() =>
        Assert.Equal("§ 84 Срок подачи возражения",
            TranslatedTitleIndexer.TitleFor(null, "", "Досудебное производство", "§ 84", isCoreLaw: false, ownTitle: "Срок подачи возражения"));

    [Fact]
    public void Own_title_is_ignored_when_german_title_exists_but_is_not_translated() =>
        Assert.Null(TranslatedTitleIndexer.TitleFor(null, "Kündigungsfrist", null, "§ 622", isCoreLaw: false, ownTitle: "своё"));

    [Fact]
    public void Own_titles_file_is_marked_unreviewed_and_in_russian()
    {
        var titles = TranslatedTitleIndexer.NormTitles;
        Assert.True(titles.Count >= 35, $"заголовков: {titles.Count}");
        Assert.Contains("stag/10", titles.Keys);
        Assert.All(titles.Values, t => Assert.Matches(@"\p{IsCyrillic}", t));
    }
}
