using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Reading;
using GesetzPortal.Web.Localization;

namespace GesetzPortal.Tests.Reading;

/// <summary>Список законов (Q17): буквы алфавита, совпадение с сокращением, порядок найденного, страницы, адреса фильтров.</summary>
public class LawDirectoryTests
{
    [Theory]
    [InlineData("BGB", 'B')]
    [InlineData("aufenthg", 'A')]
    [InlineData("ÄArbVtrG", 'A')]
    [InlineData("ÜblG1DV 1", 'U')]
    [InlineData("1. BImSchV", LawDirectory.OtherLetter)]
    [InlineData("§77Abs3/§54Abs3SGB9Bek", LawDirectory.OtherLetter)]
    public void Letter_of_abbreviation(string abbreviation, char expected) =>
        Assert.Equal(expected, LawDirectory.LetterOf(abbreviation));

    [Theory]
    [InlineData("bgb", 2)]
    [InlineData("BGB", 2)]
    [InlineData("sgb ii", 2)]   // «SGB II» — сокращение для показа
    [InlineData("SGB 2", 2)]    // юридическое
    [InlineData("aufenthg", 2)] // «AufenthG 2004» → официальное «AufenthG»
    [InlineData("aufenth", 1)]
    [InlineData("b", 0)]        // одна буква — не начало сокращения
    [InlineData("zpo", 0)]
    public void Abbreviation_match(string query, int expected) =>
        Assert.Equal(expected, LawDirectory.AbbreviationMatch(query, ["SGB II", "SGB 2", null, "BGB", "AufenthG 2004", "AufenthG"]));

    [Fact]
    public void Exact_abbreviation_beats_any_title_similarity()
    {
        var exact = LawDirectory.Score(2, null, false, 0)!.Value;
        var bestTitle = LawDirectory.Score(0, 1.0, true, 500)!.Value;
        Assert.True(exact > bestTitle);
        Assert.True(LawDirectory.Score(1, null, false, 0) > bestTitle);
    }

    [Fact]
    public void Important_law_wins_among_equally_similar_titles()
    {
        // «Mindestlohn»: MiLoG (24 ссылающихся закона) и тарифные постановления TVMindestlohn… (0)
        var milog = LawDirectory.Score(0, 0.92, true, 24)!.Value;
        var tariff = LawDirectory.Score(0, 1.0, true, 0)!.Value;
        Assert.True(milog > tariff);
    }

    [Fact]
    public void No_match_is_not_listed() => Assert.Null(LawDirectory.Score(0, null, false, 400));

    [Theory]
    [InlineData(0, 1, 1, 1)]
    [InlineData(6143, 1, 1, 123)]
    [InlineData(6143, 200, 123, 123)]
    [InlineData(50, 2, 1, 1)]
    [InlineData(51, 2, 2, 2)]
    public void Paging_clamps_page(int total, int requested, int page, int pageCount) =>
        Assert.Equal((page, pageCount), LawDirectory.Paging(total, requested));

    [Fact]
    public void List_url_keeps_filter_order_and_skips_empty()
    {
        Assert.Equal("/de/gesetze", SiteLanguage.LawListUrl("de"));
        Assert.Equal("/ru/gesetze?q=Mindest%20lohn&gebiet=arbeitsrecht&art=verordnung&buchstabe=m&seite=2",
            SiteLanguage.LawListUrl("ru", " Mindest lohn ", LegalArea.Labour, LawKind.Ordinance, 'M', 2));
        Assert.Equal("/de/gesetze?buchstabe=0", SiteLanguage.LawListUrl("de", letter: LawDirectory.OtherLetter));
    }

    [Theory]
    [InlineData("gesetz", LawKind.Law)]
    [InlineData("verordnung", LawKind.Ordinance)]
    [InlineData("sonstige", LawKind.Other)]
    public void Kind_slug_round_trip(string slug, LawKind kind)
    {
        Assert.Equal(slug, SiteLanguage.KindSlug(kind));
        Assert.Equal(kind, SiteLanguage.KindFromSlug(slug));
    }

    [Theory]
    [InlineData("a", 'A')]
    [InlineData("Z", 'Z')]
    [InlineData("0", LawDirectory.OtherLetter)]
    [InlineData("ä", null)]
    [InlineData("ab", null)]
    [InlineData("", null)]
    public void Letter_from_url(string slug, char? expected) =>
        Assert.Equal(expected, SiteLanguage.LetterFromSlug(slug));
}
