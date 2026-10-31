using GesetzPortal.Core.Laws;
using GesetzPortal.Core.Localization;

namespace GesetzPortal.Tests.Core;

public class CitationTests
{
    private static readonly Law Bgb = new() { Slug = "bgb", Abbreviation = "BGB", Title = "Bürgerliches Gesetzbuch" };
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
