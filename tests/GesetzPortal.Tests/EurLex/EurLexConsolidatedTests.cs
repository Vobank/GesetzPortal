using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.EurLex;

namespace GesetzPortal.Tests.EurLex;

/// <summary>
/// Сводная редакция Бюро публикаций ЕС (D45b) — настоящий фрагмент регламента (EU) 2024/1348 в редакции от 27.02.2026:
/// изменён регламентами (EU) 2026/463 (►M1) и 2026/464 (►M2), учтено исправление ►C1 (25.11.2025). Статьи 1, 3 (два
/// определения), 10 (сноска), 13 (исправление C1), 36, 61 (изменение M2 и строчная метка «►C1 Unionsebene ◄»).
/// </summary>
public class EurLexConsolidatedTests
{
    private static readonly Lazy<EurLexDocument> Doc = new(() =>
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "EurLex", "Real", "02024R1348-20260227-auszug.xhtml"));
        return EurLexParser.ParseDocument(stream);
    });

    [Fact]
    public void Header_date_amendments_and_corrections()
    {
        var doc = Doc.Value;
        Assert.True(doc.IsConsolidated);
        Assert.Equal("27.02.2026", doc.ConsolidationDate);
        Assert.Equal([("M1", "32026R0463"), ("M2", "32026R0464"), ("C1", "32024R1348R(01)")], doc.Modifiers.Select(m => (m.Marker, m.Celex)));
        Assert.Equal("VO (EU) 2024/1348", doc.Law.Abbreviation);
        Assert.StartsWith("Verordnung (EU) 2024/1348 des Europäischen Parlaments und des Rates vom 14. Mai 2024 zur Einführung", doc.Law.Title);
        Assert.Equal("ABl. L, 2024/1348, 22.5.2024", doc.Law.PublicationReference);
        Assert.Equal(new DateOnly(2024, 5, 14), doc.Law.EnactedOn);
        Assert.Equal("Konsolidierte Fassung vom 27.02.2026 (Amt für Veröffentlichungen der EU, Quelle: EUR-Lex); geändert durch "
            + "VO (EU) 2026/463, VO (EU) 2026/464; mit 1 Berichtigung. Rechtsverbindlich ist nur das Amtsblatt der EU.", doc.Law.StatusNote);
    }

    [Fact]
    public void Articles_paragraphs_and_lists_as_in_the_journal()
    {
        var norms = Doc.Value.Law.Norms;
        Assert.Equal(["1", "3", "10", "13", "36", "61"], norms.Select(n => n.Number));
        Assert.All(norms, n => Assert.Equal(NormKind.Article, n.Kind));
        Assert.Equal("VO-EU-2024-1348/art_36", norms[4].SourceId);    // как у исходной публикации — нормы совпадают при обновлении
        var art36 = norms[4];
        Assert.Equal("Entscheidungen über Anträge", art36.Title);
        Assert.Equal(["1", "2", "3", "4"], art36.Subsections.Select(s => s.Number).Take(4));
        // Подабзацы пронумерованного абзаца — внутри него, а не отдельными абзацами без номера
        Assert.All(art36.Subsections, s => Assert.NotNull(s.Number));
        Assert.DoesNotContain(" ,", string.Join(" ", norms.SelectMany(n => n.Subsections).Select(s => s.Text)));
        Assert.StartsWith("(1) Eine Entscheidung über einen Antrag auf internationalen Schutz", art36.Subsections[0].Text);
        Assert.StartsWith("<p>(1) Eine Entscheidung", art36.Subsections[0].Html);
        var art3 = Assert.Single(norms[1].Subsections);
        Assert.Contains("<dl class=\"gp-list\"><dt>1.</dt><dd><p>„Flüchtling“", art3.Html);
        Assert.Null(Assert.Single(norms[0].Subsections).Number);
    }

    [Fact]
    public void Markers_and_footnotes_are_not_text()
    {
        var all = string.Join("\n", Doc.Value.Law.Norms.SelectMany(n => n.Subsections).Select(s => s.Text + s.Html));
        Assert.DoesNotContain("►", all);
        Assert.DoesNotContain("▼", all);
        Assert.DoesNotContain("◄", all);
        var art61 = Doc.Value.Law.Norms.Single(n => n.Number == "61");
        Assert.Contains("(2) Ein Drittstaat kann sowohl auf Unionsebene als auch auf nationaler Ebene", art61.Subsections.Single(s => s.Number == "2").Text);
        var art10 = Doc.Value.Law.Norms.Single(n => n.Number == "10");
        Assert.Contains("Rahmenbeschluss des Rates 2002/584/JI ausgestellt wurde", string.Join(" ", art10.Subsections.Select(s => s.Text)));
    }

    [Fact]
    public void Chapters_and_sections()
    {
        var nodes = Doc.Value.Law.StructureNodes;
        Assert.Equal("Kapitel I", nodes[0].Designation);
        Assert.Equal("Allgemeine Bestimmungen", nodes[0].Title);
        Assert.Contains(nodes, n => n.Designation == "Abschnitt V");
    }

    [Theory]
    [InlineData("32026R0463", "VO (EU) 2026/463")]
    [InlineData("32024L1346", "RL (EU) 2024/1346")]
    [InlineData("32024R1348R(01)", null)]
    public void Celex_to_abbreviation(string celex, string? expected) => Assert.Equal(expected, EurLexCelex.Abbreviation(celex));

    [Fact]
    public void Consolidated_celex_maps_to_the_act() =>
        Assert.Equal("32024R1348", EurLexCelex.BaseOf("02024R1348-20260227"));
}
