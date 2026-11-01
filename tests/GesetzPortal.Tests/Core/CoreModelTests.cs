using GesetzPortal.Core.Laws;
using GesetzPortal.Core.Localization;

namespace GesetzPortal.Tests.Core;

public class CitationTests
{
    private static readonly Law Bgb = new() { Slug = "bgb", SourceSlug = "bgb", Abbreviation = "BGB", Title = "Bürgerliches Gesetzbuch" };
    private static readonly Norm P535 = new() { SourceId = "BJNR001950896BJNE053402377", Designation = "§ 535", Number = "535" };

    [Fact]
    public void Formats_citation_with_subsection() =>
        Assert.Equal("§ 535 Abs. 1 BGB", Citation.For(Bgb, P535, "1").ToString());

    [Fact]
    public void Formats_citation_without_subsection() =>
        Assert.Equal("§ 535 BGB", Citation.For(Bgb, P535).ToString());

    [Fact]
    public void Formats_citation_with_lettered_subsection() =>
        Assert.Equal("§ 573 Abs. 2a BGB", new Citation("BGB", "§ 573", "2a").ToString());

    [Fact]
    public void Builds_site_path_with_subsection_anchor() =>
        Assert.Equal("gesetze/bgb/535#abs-2", Citation.PathFor(Bgb, P535, "2"));
}

public class NormVersionTests
{
    private static Norm CreateNormWithTwoVersions()
    {
        var norm = new Norm { SourceId = "X", Designation = "§ 1", Number = "1" };
        norm.Versions.Add(new NormVersion { ValidFrom = new(2002, 1, 1), ValidTo = new(2019, 12, 31), ContentHash = "old" });
        norm.Versions.Add(new NormVersion { ValidFrom = new(2020, 1, 1), ContentHash = "new" });
        return norm;
    }

    [Fact]
    public void Current_version_is_the_one_without_end_date() =>
        Assert.Equal("new", CreateNormWithTwoVersions().CurrentVersion!.ContentHash);

    [Theory]
    [InlineData(2010, 6, 1, "old")]
    [InlineData(2019, 12, 31, "old")]
    [InlineData(2020, 1, 1, "new")]
    public void Finds_version_valid_at_date(int y, int m, int d, string expected) =>
        Assert.Equal(expected, CreateNormWithTwoVersions().VersionAt(new(y, m, d))!.ContentHash);

    [Fact]
    public void No_version_before_first_one() =>
        Assert.Null(CreateNormWithTwoVersions().VersionAt(new(1999, 1, 1)));
}

public class SupportedLanguagesTests
{
    [Fact]
    public void First_wave_has_twelve_languages_with_unique_codes()
    {
        Assert.Equal(12, SupportedLanguages.All.Count);
        Assert.Equal(12, SupportedLanguages.All.Select(l => l.Code).Distinct().Count());
    }

    [Fact]
    public void German_is_the_default_and_supported() =>
        Assert.True(SupportedLanguages.IsSupported(SupportedLanguages.German.Code));

    [Theory]
    [InlineData("ru", true)]
    [InlineData("RU", true)]
    [InlineData("ar", false)]
    [InlineData(null, false)]
    public void Checks_language_codes(string? code, bool expected) =>
        Assert.Equal(expected, SupportedLanguages.IsSupported(code));
}

public class LawNamesTests
{
    [Theory]
    [InlineData(null, "SGB 12", "SGB XII")]
    [InlineData(null, "SGB 2", "SGB II")]
    [InlineData(null, "SGB 9", "SGB IX")]
    [InlineData(null, "SGB 14", "SGB XIV")]
    [InlineData("AufenthG", "AufenthG 2004", "AufenthG")]
    [InlineData(null, "BGB", "BGB")]
    [InlineData(null, "SGBV", "SGBV")]
    public void Display_abbreviation(string? official, string juristic, string expected) =>
        Assert.Equal(expected, LawNames.DisplayAbbreviation(official, juristic));

    [Theory]
    [InlineData("Sozialgesetzbuch (SGB) Zwölftes Buch (XII) - Sozialhilfe - (Artikel 1 des Gesetzes vom 27. Dezember 2003, BGBl. I S. 3022)",
        "Sozialgesetzbuch Zwölftes Buch – Sozialhilfe")]
    [InlineData("Sozialgesetzbuch (SGB) Zweites Buch (II) - Grundsicherung für Arbeitsuchende",
        "Sozialgesetzbuch Zweites Buch – Grundsicherung für Arbeitsuchende")]
    [InlineData("Bürgerliches Gesetzbuch", "Bürgerliches Gesetzbuch")]
    [InlineData("Gesetz über den Aufenthalt, die Erwerbstätigkeit und die Integration von Ausländern im Bundesgebiet",
        "Gesetz über den Aufenthalt, die Erwerbstätigkeit und die Integration von Ausländern im Bundesgebiet")]
    [InlineData("Verordnung (EU) Nr. 1", "Verordnung (EU) Nr. 1")]
    public void Display_title(string title, string expected) =>
        Assert.Equal(expected, LawNames.DisplayTitle(title));
}

public class LawUrlSlugTests
{
    [Theory]
    [InlineData("AufenthG", "aufenthg")]
    [InlineData("AsylG", "asylg")]
    [InlineData("SGB XII", "sgb-xii")]
    [InlineData("SGB II", "sgb-ii")]
    [InlineData("StAG", "stag")]
    [InlineData("FreizügG/EU", "freizuegg-eu")]
    [InlineData("BGB", "bgb")]
    [InlineData("  ", "")]
    public void Builds_short_readable_slug(string abbreviation, string expected) =>
        Assert.Equal(expected, LawNames.UrlSlug(abbreviation));

    [Fact]
    public void Slug_comes_from_display_abbreviation()
    {
        var law = new Law { Slug = "", SourceSlug = "sgb_12", Abbreviation = "SGB 12", Title = "Sozialgesetzbuch" };
        Assert.Equal("sgb-xii", LawNames.UrlSlug(law.DisplayAbbreviation));
    }
}

public class AmendmentNotesTests
{
    [Fact]
    public void Keeps_only_notes_about_amendments()
    {
        var notes = LawNames.AmendmentNotes(
            "Neugefasst durch Bek. v. 2.1.2002 I 42, 2909; 2003, 738; | zuletzt geändert durch Art. 6 G v. 23.7.2026 I Nr. 226 " +
            "| Änderung durch Art. 4 G v. 22.10.2026 I Nr. 320 textlich nachgewiesen, dokumentarisch noch nicht abschließend bearbeitet " +
            "| Mittelbare Änderung durch Art. 154a Nr. 3 G v. 20.11.2019 I 1626 ist nicht ausführbar " +
            "| Dieses G ersetzt das G 26-5 v. 16.7.1982 I 946 (AsylVfG)");
        Assert.Equal(
            ["zuletzt geändert durch Art. 6 G v. 23.7.2026 I Nr. 226",
             "Änderung durch Art. 4 G v. 22.10.2026 I Nr. 320 textlich nachgewiesen, dokumentarisch noch nicht abschließend bearbeitet"],
            notes);
    }

    [Fact]
    public void No_status_no_notes() => Assert.Empty(LawNames.AmendmentNotes(null));
}
