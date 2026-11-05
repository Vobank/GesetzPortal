using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.EurLex;

namespace GesetzPortal.Tests.EurLex;

/// <summary>
/// Разбор акта ЕС из XHTML Бюро публикаций ЕС (D45) — на настоящем фрагменте регламента (EU) 2024/1348
/// (Asylverfahrensverordnung): шапка, глава I со статьями 1–3 (в статье 3 — первые три определения), глава III раздел III
/// со статьёй 36. Фрагмент получен с publications.europa.eu (тот же текст, что на EUR-Lex), лишнее удалено.
/// </summary>
public class EurLexParserTests
{
    private static readonly Lazy<GesetzPortal.Infrastructure.Gii.GiiLaw> Law = new(() =>
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "EurLex", "Real", "32024R1348-auszug.xhtml"));
        return EurLexParser.Parse(stream);
    });

    [Fact]
    public void Header_title_and_publication()
    {
        var law = Law.Value;
        Assert.Equal("VO (EU) 2024/1348", law.Abbreviation);
        Assert.StartsWith("Verordnung (EU) 2024/1348 des Europäischen Parlaments und des Rates vom 14. Mai 2024 zur Einführung", law.Title);
        Assert.Equal(new DateOnly(2024, 5, 14), law.EnactedOn);
        Assert.Equal("ABl. L, 2024/1348, 22.5.2024", law.PublicationReference);
        Assert.Contains("EUR-Lex", law.StatusNote);
    }

    [Fact]
    public void Articles_are_norms_of_kind_article()
    {
        var norms = Law.Value.Norms;
        Assert.Equal(["1", "2", "3", "36"], norms.Select(n => n.Number));
        Assert.All(norms, n => Assert.Equal(NormKind.Article, n.Kind));
        Assert.Equal("Art. 36", norms[3].Designation);
        Assert.Equal("VO-EU-2024-1348/art_36", norms[3].SourceId);   // уникален во всей базе (Norms.SourceId)
        Assert.Equal("Entscheidungen über Anträge", norms[3].Title);
        Assert.Equal("Gegenstand", norms[0].Title);
    }

    [Fact]
    public void Numbered_paragraphs_become_subsections()
    {
        var art36 = Law.Value.Norms.Single(n => n.Number == "36");
        Assert.Equal(["1", "2", "3", "4"], art36.Subsections.Select(s => s.Number).Take(4));
        Assert.StartsWith("(1) Eine Entscheidung über einen Antrag auf internationalen Schutz wird dem Antragsteller schriftlich", art36.Subsections[0].Text);
        Assert.StartsWith("<p>(1) Eine Entscheidung", art36.Subsections[0].Html);
        // Статья без абзацев — один абзац без номера
        var art1 = Law.Value.Norms[0];
        Assert.Null(Assert.Single(art1.Subsections).Number);
        Assert.Contains("Verordnung (EU) 2024/1347", art1.Subsections[0].Text);
    }

    [Fact]
    public void Lists_become_definition_lists()
    {
        var art3 = Law.Value.Norms.Single(n => n.Number == "3");
        var s = Assert.Single(art3.Subsections);
        Assert.Contains("<dl class=\"gp-list\"><dt>1.</dt><dd><p>„Flüchtling“ einen Drittstaatsangehörigen", s.Html);
        Assert.Contains("1. „Flüchtling“", s.Text);
        Assert.Equal(3, s.Html.Split("<dt>").Length - 1);
    }

    [Fact]
    public void Chapters_and_sections_become_the_outline()
    {
        var nodes = Law.Value.StructureNodes;
        Assert.Equal(["001", "002", "002001"], nodes.Select(n => n.Code));
        Assert.Equal("Kapitel I", nodes[0].Designation);
        Assert.Equal("Kapitel III", nodes[1].Designation);
        Assert.Equal("Abschnitt III", nodes[2].Designation);
        Assert.Equal("002001", Law.Value.Norms.Single(n => n.Number == "36").StructureCode);
        Assert.Equal("001", Law.Value.Norms[0].StructureCode);
    }

    [Fact]
    public void Internal_and_external_references_are_found()
    {
        var art1 = Law.Value.Norms[0].Subsections[0];
        var art3 = Law.Value.Norms.Single(n => n.Number == "3").Subsections[0];
        Assert.Contains(art3.References, r => r.NormNumber == "12" && r.IsExternal);
        Assert.DoesNotContain(art1.References, r => r.IsInternal);
    }

    [Theory]
    [InlineData("VERORDNUNG (EU) 2024/1348 DES EUROPÄISCHEN PARLAMENTS UND DES RATES", "Verordnung (EU) 2024/1348 des Europäischen Parlaments und des Rates")]
    [InlineData("KAPITEL III", "Kapitel III")]
    [InlineData("Entscheidungen über Anträge", "Entscheidungen über Anträge")]
    public void Upper_case_titles_are_normalized(string input, string expected) =>
        Assert.Equal(expected, EurLexParser.NormalizeCase(input));
}

/// <summary>Источник закона по адресу источника (D45).</summary>
public class LawSourcesTests
{
    [Fact]
    public void EurLex_source_slug_round_trip()
    {
        var slug = LawSources.EurLexSourceSlug("32024R1348");
        Assert.Equal("eurlex-32024r1348", slug);
        Assert.True(LawSources.IsEurLex(slug));
        Assert.Equal("32024R1348", LawSources.Celex(slug));
        Assert.Equal("https://eur-lex.europa.eu/legal-content/DE/TXT/?uri=CELEX:32024R1348", LawSources.EurLexUrl(slug));
        Assert.False(LawSources.IsEurLex("aufenthg_2004"));
        Assert.Null(LawSources.Celex("aufenthg_2004"));
    }
}
