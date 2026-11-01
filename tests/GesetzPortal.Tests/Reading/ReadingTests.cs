using System.Xml.Linq;
using GesetzPortal.Core.Laws;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Reading;

namespace GesetzPortal.Tests.Reading;

public class ReferenceLinkerTests
{
    private static OutgoingLink L(string raw, string number, string law = "bgb", string? abs = null) =>
        new(raw, number, law, number, abs);

    private static string Href(OutgoingLink l) => Citation.UrlFor("de", l.TargetLawSlug, l.TargetSegment, l.TargetSubsection);

    [Fact]
    public void Links_whole_reference_to_a_single_norm()
    {
        var html = "<p>nach &#167; 573 Abs. 2 gilt</p>";
        var result = ReferenceLinker.Link(html, [L("§ 573 Abs. 2", "573", abs: "2")], Href);
        Assert.Equal("<p>nach <a class=\"gp-ref\" href=\"/de/gesetze/bgb/573#abs-2\">&#167; 573 Abs. 2</a> gilt</p>", result);
    }

    [Fact]
    public void Links_each_number_of_a_list_separately()
    {
        var html = "<p>nach den &#167;&#167; 80a bis 82, 84 StGB</p>";
        var raw = "§§ 80a bis 82, 84 StGB";
        var result = ReferenceLinker.Link(html, [L(raw, "80a", "stgb"), L(raw, "82", "stgb"), L(raw, "84", "stgb")], Href);
        Assert.Contains("&#167;&#167; <a class=\"gp-ref\" href=\"/de/gesetze/stgb/80a\">80a</a> bis ", result);
        Assert.Contains("<a class=\"gp-ref\" href=\"/de/gesetze/stgb/82\">82</a>, ", result);
        Assert.Contains("<a class=\"gp-ref\" href=\"/de/gesetze/stgb/84\">84</a> StGB", result);
        Assert.DoesNotContain(">167<", result); // цифры внутри "&#167;" не трогаются
    }

    [Fact]
    public void Does_not_link_inside_a_longer_number()
    {
        var html = "<p>&#167; 5a und &#167; 5</p>";
        var result = ReferenceLinker.Link(html, [L("§ 5", "5")], Href);
        Assert.Equal("<p>&#167; 5a und <a class=\"gp-ref\" href=\"/de/gesetze/bgb/5\">&#167; 5</a></p>", result);
    }

    [Fact]
    public void Longer_reference_wins_at_the_same_position()
    {
        var html = "<p>&#167; 5 BGB</p>";
        var result = ReferenceLinker.Link(html, [L("§ 5", "5", "stgb"), L("§ 5 BGB", "5")], Href);
        Assert.Equal("<p><a class=\"gp-ref\" href=\"/de/gesetze/bgb/5\">&#167; 5 BGB</a></p>", result);
    }

    [Fact]
    public void Does_not_link_single_paragraph_inside_double_paragraph_sign()
    {
        var html = "<p>&#167;&#167; 5 bis 7</p>";
        Assert.Equal(html, ReferenceLinker.Link(html, [L("§ 5", "5")], Href));
    }

    [Fact]
    public void Same_text_with_different_targets_is_not_linked()
    {
        var html = "<p>&#167; 5 und &#167; 5</p>";
        var result = ReferenceLinker.Link(html, [L("§ 5", "5", "bgb"), L("§ 5", "5", "stgb")], Href);
        Assert.Equal(html, result);
    }

    [Fact]
    public void Address_is_html_encoded()
    {
        var result = ReferenceLinker.Link("<p>&#167; 1</p>", [new OutgoingLink("§ 1", "1", "a\"b", "1", null)], Href);
        Assert.DoesNotContain("a\"b", result);
    }
}

public class SiteLanguageTests
{
    [Theory]
    [InlineData("ru-RU,ru;q=0.9,en-US;q=0.8,en;q=0.7", "ru")]
    [InlineData("en;q=0.5, de;q=0.9", "de")]
    [InlineData("pt-BR", "pt")]
    [InlineData("ja, uk;q=0.3", "uk")]
    [InlineData("*", null)]
    [InlineData("", null)]
    [InlineData("tr;q=0, fr", "fr")]
    public void Picks_best_supported_language_from_accept_language(string header, string? expected) =>
        Assert.Equal(expected, SupportedLanguages.BestMatch(header)?.Code);

    [Theory]
    [InlineData("/ru/gesetze/bgb", "ru")]
    [InlineData("/de", "de")]
    [InlineData("/xx/gesetze", null)]
    [InlineData("/", null)]
    [InlineData("/not-found", null)]
    public void Reads_language_from_path(string path, string? expected) =>
        Assert.Equal(expected, SupportedLanguages.FromPath(path)?.Code);
}

public class CitationUrlTests
{
    [Fact]
    public void Builds_language_prefixed_urls()
    {
        Assert.Equal("/ru/gesetze/bgb", Citation.UrlFor("ru", "bgb"));
        Assert.Equal("/de/gesetze/bgb/535a#abs-2", Citation.UrlFor("de", "bgb", "535a", "2"));
        Assert.Equal("/en/gesetze/sgb_12/anlage", Citation.UrlFor("en", "sgb_12", "anlage"));
    }

    [Fact]
    public void Cites_with_official_abbreviation()
    {
        var law = new Law { Slug = "aufenthg", SourceSlug = "aufenthg_2004", Abbreviation = "AufenthG 2004", OfficialAbbreviation = "AufenthG", Title = "Aufenthaltsgesetz" };
        var norm = new Norm { SourceId = "X", Designation = "§ 60a", Number = "60a" };
        Assert.Equal("§ 60a AufenthG", Citation.For(law, norm).ToString());
    }
}

public class ReadingImportTests
{
    [Theory]
    [InlineData("AsylG", "AsylVfG 1992", LegalArea.Migration)]
    [InlineData(null, "AufenthG 2004", LegalArea.Unclassified)]
    [InlineData("StAG", "RuStAG", LegalArea.Migration)]
    [InlineData(null, "BGB", LegalArea.Civil)]
    public void Area_is_found_by_official_abbreviation_first(string? official, string juristic, LegalArea expected) =>
        Assert.Equal(expected, LawCatalog.AreaFor(official, juristic));

    [Fact]
    public void Paragraph_with_list_is_rendered_as_block()
    {
        var content = XElement.Parse("<Content><P>(1) Es gilt: <DL><DT>1.</DT><DD><LA>eins</LA></DD></DL></P></Content>");
        var html = Assert.Single(ContentRenderer.Render(content)).Html;
        Assert.StartsWith("<div class=\"gp-p\">", html);
        Assert.DoesNotContain("<p>", html);
    }
}

public class SearchLanguageGateTests
{
    [Theory]
    [InlineData("Mord", true)]
    [InlineData("§ 573 BGB", true)]
    [InlineData("Kündigung durch den Vermieter wegen Eigenbedarf", true)]
    [InlineData("Wer ist Kaufmann im Sinne des Handelsgesetzbuchs?", true)]
    [InlineData("What is the notice period for a tenant who wants to terminate a lease?", false)]
    [InlineData("Kiracı kira sözleşmesini en geç ne zaman feshetmeli, fesih süresi nedir?", false)]
    [InlineData("Какое наказание предусмотрено за мошенничество?", false)]
    [InlineData("Hırsızlığın cezası nedir?", true)] // короткий запрос — по словам ищем всегда
    public void Text_search_only_for_german_or_short_queries(string query, bool expected) =>
        Assert.Equal(expected, GesetzPortal.Infrastructure.Search.LawSearch.UseTextSearch(query));
}
