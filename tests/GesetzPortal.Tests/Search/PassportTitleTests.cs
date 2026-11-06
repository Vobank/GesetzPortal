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

/// <summary>Порядок норм внутри закона по близости абзаца (S16b): места закона и порядок законов не меняются.</summary>
public class WithinLawOrderTests
{
    [Fact]
    public void Closer_norm_of_the_same_law_moves_up_into_the_law_slot()
    {
        // BGB 1567 (0,45), StGB (0,30), BGB 1565 (0,37) → BGB-места 0 и 2: сначала 1565, потом 1567; StGB на месте
        var order = LawSearch.ReorderWithinLaw([(1567, 1, 0.45, false), (242, 2, 0.30, false), (1565, 1, 0.37, false)], minGap: 0.04);
        Assert.Equal([1565, 242, 1567], order);
    }

    [Fact]
    public void Nearly_equal_distances_keep_the_original_order() =>
        Assert.Equal([3, 7], LawSearch.ReorderWithinLaw([(3, 1, 0.402, false), (7, 1, 0.400, false)], minGap: 0.04));

    [Fact]
    public void Norms_found_only_by_words_go_after_norms_found_by_meaning() =>
        Assert.Equal([7, 3], LawSearch.ReorderWithinLaw([(3, 1, null, false), (7, 1, 0.42, false)], minGap: 0.04));

    [Fact]
    public void Direct_citation_stays_in_place() =>
        Assert.Equal([573, 574, 575], LawSearch.ReorderWithinLaw([(573, 1, 0.60, true), (574, 1, 0.50, false), (575, 1, 0.55, false)], minGap: 0.04));
}

/// <summary>Термины словаря как дополнительный список поиска (S16c) — по умолчанию выключено (замер не прошёл).</summary>
public class DictionaryExpansionTests
{
    private static SynonymMatch M(string term) => new("алименты", "алименты", term, null, false, []);

    [Fact]
    public void Expansion_query_joins_distinct_terms() =>
        Assert.Equal("Kindesunterhalt, Ehescheidung", LawSearch.ExpansionQuery([M("Kindesunterhalt"), M("Ehescheidung"), M("kindesunterhalt")]));

    [Fact]
    public void No_terms_no_expansion() => Assert.Null(LawSearch.ExpansionQuery([]));

    [Fact]
    public void Off_by_default() => Assert.False(new SearchOptions().DictionaryExpansion);
}
