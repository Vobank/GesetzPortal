using System.Text;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;

namespace GesetzPortal.Tests.Gii;

public class GiiXmlParserTests
{
    private static GiiLaw ParseSample()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(GiiSample.Xml.TrimStart()));
        return GiiXmlParser.Parse(stream);
    }

    [Fact]
    public void Reads_law_metadata()
    {
        var law = ParseSample();
        Assert.Equal("BGB", law.Abbreviation);
        Assert.Equal("Bürgerliches Gesetzbuch", law.Title);
        Assert.Equal(new DateOnly(1896, 8, 18), law.EnactedOn);
        Assert.Equal("RGBl 1896, 195", law.PublicationReference);
        Assert.Equal("Neugefasst durch Bek. v. 2.1.2002 I 42", law.StatusNote);
    }

    [Fact]
    public void Reads_structure_tree()
    {
        var law = ParseSample();
        Assert.Equal(2, law.StructureNodes.Count);
        var abschnitt = law.StructureNodes[1];
        Assert.Equal("Abschnitt 8", abschnitt.Designation);
        Assert.Equal("020", abschnitt.ParentCode);
        Assert.Null(law.StructureNodes[0].ParentCode);
    }

    [Fact]
    public void Skips_table_of_contents_and_keeps_norms_in_order()
    {
        var law = ParseSample();
        Assert.Equal(["§ 535", "§ 573", "§§ 574 bis 576", "Anlage 1"], law.Norms.Select(n => n.Designation));
        Assert.True(law.Norms.Select(n => n.Order).SequenceEqual(law.Norms.Select(n => n.Order).Order()));
        Assert.All(law.Norms, n => Assert.Equal("020080", n.StructureCode));
    }

    [Fact]
    public void Splits_norm_into_numbered_subsections_without_footnotes()
    {
        var p535 = ParseSample().Norms[0];
        Assert.Equal(NormKind.Section, p535.Kind);
        Assert.Equal("535", p535.Number);
        Assert.Equal("Inhalt und Hauptpflichten des Mietvertrags", p535.Title);
        Assert.Equal(["1", "2"], p535.Subsections.Select(s => s.Number));
        Assert.StartsWith("(1) Durch den Mietvertrag wird der Vermieter verpflichtet, dem Mieter den Gebrauch der Mietsache", p535.Subsections[0].Text);
        Assert.DoesNotContain("Fußnote", p535.Subsections[0].Text);
        Assert.False(p535.IsRepealed);
    }

    [Fact]
    public void Keeps_lists_inside_subsection_and_supports_lettered_numbers()
    {
        var p573 = ParseSample().Norms[1];
        Assert.Equal(["1", "2", "2a", "3"], p573.Subsections.Select(s => s.Number));

        var abs2 = p573.Subsections[1];
        Assert.Contains("\n1. der Mieter seine vertraglichen Pflichten", abs2.Text);
        Assert.Contains("\n2. der Vermieter die Räume", abs2.Text);
        Assert.Contains("<dl class=\"gp-list\">", abs2.Html);
        Assert.Contains("<dt>1.</dt>", abs2.Html);
    }

    [Fact]
    public void Extracts_cross_references()
    {
        var refs = ParseSample().Norms[1].Subsections[2].References;
        Assert.Collection(refs,
            r => { Assert.Equal("573a", r.NormNumber); Assert.Null(r.LawAbbreviation); },
            r => { Assert.Equal("242", r.NormNumber); Assert.Equal("BGB", r.LawAbbreviation); },
            r =>
            {
                Assert.Equal("7", r.NormNumber);
                Assert.Equal("2", r.SubsectionNumber);
                Assert.Equal("SGB II", r.LawAbbreviation);
            });
    }

    [Fact]
    public void Detects_repealed_norms_and_annexes()
    {
        var law = ParseSample();
        var repealed = law.Norms[2];
        Assert.True(repealed.IsRepealed);
        Assert.Equal("574-bis-576", repealed.Number);

        var annex = law.Norms[3];
        Assert.Equal(NormKind.Annex, annex.Kind);
        Assert.Equal("anlage-1", annex.Number);
        Assert.Contains("Name | Wert <1>", annex.Subsections[0].Text);
        Assert.Contains("Wert &lt;1&gt;", annex.Subsections[0].Html);
    }

    [Theory]
    [InlineData("§ 1", NormKind.Section, "1")]
    [InlineData("§ 535a", NormKind.Section, "535a")]
    [InlineData("Art 1", NormKind.Article, "1")]
    [InlineData("Art. 20a", NormKind.Article, "20a")]
    [InlineData("Artikel 3", NormKind.Article, "3")]
    [InlineData("Eingangsformel", NormKind.Preamble, "eingangsformel")]
    [InlineData("Präambel", NormKind.Preamble, "praeambel")]
    public void Classifies_designations(string designation, NormKind kind, string number)
    {
        var (k, n) = GiiXmlParser.ClassifyDesignation(designation);
        Assert.Equal(kind, k);
        Assert.Equal(number, n);
    }
}

public class ReferenceExtractorTests
{
    [Theory]
    [InlineData("gemäß § 573 Abs. 2 Nr. 1", "573", "2", null)]
    [InlineData("nach § 242 BGB", "242", null, "BGB")]
    [InlineData("Art. 3 Abs. 1 GG gilt", "3", "1", "GG")]
    [InlineData("§ 1 Abs. 1 Satz 2 Nr. 3 Buchstabe a SGB II", "1", "1", "SGB II")]
    [InlineData("§ 5 Die Vorschrift", "5", null, null)]
    [InlineData("§ 60a AufenthG", "60a", null, "AufenthG")]
    public void Parses_reference(string text, string norm, string? abs, string? law)
    {
        var r = Assert.Single(ReferenceExtractor.Extract(text));
        Assert.Equal(norm, r.NormNumber);
        Assert.Equal(abs, r.SubsectionNumber);
        Assert.Equal(law, r.LawAbbreviation);
    }

    [Theory]
    [InlineData("SGB II", "SGB2")]
    [InlineData("SGB 2", "SGB2")]
    [InlineData("SGB XII", "SGB12")]
    [InlineData("AufenthG", "AUFENTHG")]
    public void Normalizes_abbreviations(string input, string expected) =>
        Assert.Equal(expected, ReferenceExtractor.NormalizeAbbreviation(input));
}

public class GiiClientAndCatalogTests
{
    [Theory]
    [InlineData("http://www.gesetze-im-internet.de/bgb/xml.zip", "bgb")]
    [InlineData(" https://www.gesetze-im-internet.de/aufenthg_2004/xml.zip ", "aufenthg_2004")]
    [InlineData("https://www.gesetze-im-internet.de/bgb/index.html", null)]
    [InlineData("kein link", null)]
    public void Extracts_slug_from_toc_link(string link, string? expected) =>
        Assert.Equal(expected, GiiClient.SlugFromLink(link));

    [Fact]
    public void Core_laws_are_marked_and_classified()
    {
        Assert.True(LawCatalog.IsConsultationCore("BGB"));
        Assert.False(LawCatalog.IsConsultationCore("kaeaano"));
        Assert.Equal(LegalArea.Migration, LawCatalog.AreaFor("AufenthG"));
        Assert.Equal(LegalArea.Social, LawCatalog.AreaFor("SGB 2"));
        Assert.Equal(LegalArea.Unclassified, LawCatalog.AreaFor("XYZ"));
    }
}
