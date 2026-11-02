using System.Text;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Areas;
using GesetzPortal.Web.Localization;

namespace GesetzPortal.Tests.Reading;

/// <summary>Отрасли законов (Q18): правила по названию, файл law-areas.json, отрасли на сайте.</summary>
public class LawAreaTests
{
    [Theory]
    [InlineData("Sozialgesetzbuch (SGB) Fünftes Buch (V) - Gesetzliche Krankenversicherung", LegalArea.Social)]
    [InlineData("Kraftfahrzeugsteuergesetz", LegalArea.Tax)]                      // «steuer» раньше «Kraftfahrzeug»
    [InlineData("Abkommen zur Vermeidung der Doppelbesteuerung von Schifffahrtsunternehmen", LegalArea.Tax)]
    [InlineData("Verordnung über die Berufsausbildung zum Kaufmann im Einzelhandel", LegalArea.Education)]
    [InlineData("Rechtsnormen des Tarifvertrags zur Regelung eines Mindestlohnes im Gerüstbauerhandwerk", LegalArea.Labour)]
    [InlineData("Approbationsordnung für Ärzte", LegalArea.Health)]
    [InlineData("Gesetz über die Rechtsstellung ausländischer Streitkräfte bei vorübergehenden Aufenthalten", LegalArea.Defence)]
    [InlineData("Straßenverkehrs-Ordnung", LegalArea.Transport)]
    [InlineData("Aufenthaltsverordnung", LegalArea.Migration)]
    [InlineData("Allgemeine Anordnung über die Vertretung bei Klagen aus dem Beamtenverhältnis im Bereich des Bundeseisenbahnvermögens", LegalArea.Administrative)]
    [InlineData("Gesetz über die Bundesnetzagentur für Elektrizität, Gas, Telekommunikation, Post und Eisenbahnen", LegalArea.Economy)]
    [InlineData("Verordnung über die Ausbildungsförderung für Medizinalfachberufe und für Pflegeberufe", LegalArea.Social)] // BAföG — Sozialrecht (список Q18)
    [InlineData("Verordnung über das Meisterprüfungsberufsbild im Maurer- und Betonbauer-Handwerk", LegalArea.Economy)]
    public void Title_rule(string title, LegalArea expected) =>
        Assert.Equal(expected, LawAreaRules.AreaFromTitle(title));

    [Theory]
    [InlineData("Bürgerliches Gesetzbuch")]
    [InlineData("Verordnung über die Steuerung von Netzanschlüssen")] // «Steuerung» — не налоги
    [InlineData("Gesetz über das Verfahren in Familiensachen")]       // «Verfahren» — правила нет, решает модель
    public void No_rule_without_clear_sign(string title) =>
        Assert.Null(LawAreaRules.AreaFromTitle(title));

    [Fact]
    public void Area_file_round_trip_one_line_per_law()
    {
        LawAreaFileEntry[] entries =
        [
            new("milov4", LegalArea.Labour, LegalAreaSource.ParentLaw, "milog"),
            new("abc", LegalArea.Unclassified, LegalAreaSource.Model, "unsure: Economy"),
            new("aabg", LegalArea.Social, LegalAreaSource.TitleRule),
        ];
        var text = LawAreaSync.Serialize(entries);
        Assert.Equal(5, text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length); // [ + 3 строки + ]
        Assert.DoesNotContain("\"note\":null", text);
        Assert.Contains("\"area\":\"Labour\"", text);
        var back = LawAreaSync.Parse(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        Assert.Equal(entries.OrderBy(e => e.Law, StringComparer.Ordinal), back);
    }

    [Fact]
    public void Embedded_area_file_has_known_areas_only()
    {
        var entries = LawAreaSync.LoadEmbedded();
        Assert.NotEmpty(entries);
        Assert.All(entries, e => Assert.NotEqual(LegalAreaSource.Catalog, e.Source));
        Assert.Equal(entries.Count, entries.Select(e => e.Law).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Every_area_has_a_unique_url_and_a_place_in_the_list()
    {
        var all = Enum.GetValues<LegalArea>();
        Assert.Equal(all.Length, all.Select(SiteLanguage.AreaSlug).Distinct().Count());
        Assert.All(all, a => Assert.Equal(a, SiteLanguage.AreaFromSlug(SiteLanguage.AreaSlug(a))));
        Assert.Equal(all.Order(), SiteLanguage.AreaOrder.Order());
    }
}
