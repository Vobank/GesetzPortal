using GesetzPortal.Web.Localization;
using System.Globalization;

namespace GesetzPortal.Tests.Web;

/// <summary>Число со словом в нужной форме (полоса доверия на главной, дизайн A, 09.11.2026).</summary>
public class PluralTests
{
    private const string Ru = "{0} закон и постановление|{0} закона и постановления|{0} законов и постановлений";

    [Theory]
    [InlineData(1, "1 закон и постановление")]
    [InlineData(3, "3 закона и постановления")]
    [InlineData(11, "11 законов и постановлений")]
    [InlineData(22, "22 закона и постановления")]
    [InlineData(6151, "6 151 закон и постановление")]
    [InlineData(6145, "6 145 законов и постановлений")]
    public void Russian_three_forms(int n, string expected) =>
        Assert.Equal(expected, SiteLanguage.Plural(n, Ru, CultureInfo.GetCultureInfo("ru")).Replace(' ', ' '));

    [Theory]
    [InlineData(1, "1 ustawa i rozporządzenie")]
    [InlineData(22, "22 ustawy i rozporządzenia")]
    [InlineData(12, "12 ustaw i rozporządzeń")]
    [InlineData(25, "25 ustaw i rozporządzeń")]
    public void Polish_three_forms(int n, string expected) =>
        Assert.Equal(expected, SiteLanguage.Plural(n, "{0} ustawa i rozporządzenie|{0} ustawy i rozporządzenia|{0} ustaw i rozporządzeń",
            CultureInfo.GetCultureInfo("pl")));

    [Fact]
    public void German_two_forms_with_thousands_separator()
    {
        var de = CultureInfo.GetCultureInfo("de");
        Assert.Equal("1 Gesetz oder Verordnung", SiteLanguage.Plural(1, "{0} Gesetz oder Verordnung|{0} Gesetze und Verordnungen", de));
        Assert.Equal("6.151 Gesetze und Verordnungen", SiteLanguage.Plural(6151, "{0} Gesetz oder Verordnung|{0} Gesetze und Verordnungen", de));
    }
}
