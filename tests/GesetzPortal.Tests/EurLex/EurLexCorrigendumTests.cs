using GesetzPortal.Infrastructure.EurLex;

namespace GesetzPortal.Tests.EurLex;

/// <summary>
/// Исправления актов ЕС (D45b) — на настоящих документах: регламент (EU) 2024/1349 из Официального журнала и два его
/// немецких исправления (ABl. L 2025/90924 от 25.11.2025 — 10 правок; ABl. L 2026/90093 от 6.2.2026 — название), которые ещё
/// не вошли в сводную редакцию Бюро публикаций.
/// </summary>
public class EurLexCorrigendumTests
{
    private static string Real(string name) => Path.Combine(AppContext.BaseDirectory, "EurLex", "Real", name);

    private static IReadOnlyList<CorrigendumItem> Items(string name)
    {
        using var stream = File.OpenRead(Real(name));
        return EurLexCorrigendum.Parse(stream);
    }

    [Fact]
    public void Parses_locations_old_and_new_text()
    {
        var items = Items("32024R1349R01.xhtml");
        Assert.Equal(10, items.Count);
        Assert.Equal(5, items.Count(i => i.Location.Contains("Erwägungsgrund")));
        var art5 = items.Single(i => i.Location == "Seite 6, Artikel 5 Absatz 3");
        Assert.StartsWith("(3) Die in Artikel 4 Absatz 1 dieser Verordnung genannten Personen", art5.Old);
        Assert.EndsWith("für die öffentliche Sicherheit und Ordnung oder für die nationale Sicherheit darstellen.", art5.Old);
        Assert.EndsWith("für die öffentliche Ordnung, die öffentliche Sicherheit oder die nationale Sicherheit darstellen.", art5.New);
        Assert.DoesNotContain("„", art5.Old[..1]);
    }

    [Fact]
    public void Applies_article_corrections_and_skips_recitals()
    {
        GesetzPortal.Infrastructure.Gii.GiiLaw law;
        using (var stream = File.OpenRead(Real("32024R1349.xhtml"))) law = EurLexParser.Parse(stream);
        var (corrected, results) = EurLexCorrigendum.Apply(law, [.. Items("32024R1349R01.xhtml"), .. Items("32024R1349R02.xhtml")]);

        Assert.Equal(5, results.Count(r => r.Outcome == CorrigendumOutcome.NotLoaded));     // соображения не загружаются
        Assert.DoesNotContain(results, r => r.Outcome == CorrigendumOutcome.NotFound);
        Assert.Equal(6, results.Count(r => r.Outcome is CorrigendumOutcome.Applied or CorrigendumOutcome.AppliedPlain));

        var art5 = corrected.Norms.Single(n => n.Number == "5").Subsections.Single(s => s.Number == "3");
        Assert.Contains("eine Gefahr für die öffentliche Ordnung, die öffentliche Sicherheit oder die nationale Sicherheit darstellen", art5.Text);
        Assert.Contains("die öffentliche Ordnung, die öffentliche Sicherheit oder die nationale Sicherheit darstellen", art5.Html);
        var art2 = string.Join(" ", corrected.Norms.Single(n => n.Number == "2").Subsections.Select(s => s.Text));
        Assert.Contains("als Bezugnahmen auf gleichwertige Bestimmungen zu verstehen", art2);
        // Название (исправление 6.2.2026): «eines Rückkehrverfahrens» вместо «des Rückführungsverfahrens»
        Assert.Contains("zur Festlegung eines Rückkehrverfahrens an der Grenze", corrected.Title);
        // Остальные статьи не тронуты
        Assert.Equal(law.Norms.Single(n => n.Number == "1").Subsections, corrected.Norms.Single(n => n.Number == "1").Subsections);
    }
}
