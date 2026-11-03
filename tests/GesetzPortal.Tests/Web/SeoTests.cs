using GesetzPortal.Infrastructure.Reading;
using GesetzPortal.Web.Consultation;

namespace GesetzPortal.Tests.Web;

/// <summary>Подготовка к поисковикам (D33): по умолчанию выключено.</summary>
public class SeoTests
{
    [Fact]
    public void Indexing_is_off_by_default_and_robots_forbids_everything()
    {
        Assert.False(new SeoOptions().IndexingEnabled);
        Assert.Equal("User-agent: *\nDisallow: /\n", Seo.RobotsTxt(false, "https://example.de"));
    }

    [Fact]
    public void Enabled_robots_hides_search_and_points_to_sitemap()
    {
        var robots = Seo.RobotsTxt(true, "https://example.de/");
        Assert.Contains("Disallow: /*/suche", robots);
        Assert.Contains("Disallow: /*/frage", robots);
        Assert.Contains("Sitemap: https://example.de/sitemap.xml", robots);
    }

    [Fact]
    public void Sitemap_has_laws_and_norms_on_visible_languages()
    {
        var urls = Seo.Urls([new("bgb", null), new("bgb", "573"), new("egbgb", "BJNR006049896BJNE000203377")], ["de", "ru"]);
        Assert.Contains("/ru/gesetze/bgb/573", urls);
        Assert.Contains("/de/gesetze/bgb", urls);
        Assert.Contains("/de/glossar", urls);
        Assert.Equal(12, urls.Count);
        Assert.Contains("<loc>https://example.de/de/gesetze/a&amp;b</loc>", Seo.Sitemap("https://example.de", ["/de/gesetze/a&b"]));
    }

    [Fact]
    public void Json_ld_cannot_close_the_script_tag()
    {
        var json = Seo.LegislationJsonLd("</script><script>alert(1)</script>", "§ 573 BGB", "https://example.de/de/gesetze/bgb/573", "BGB", "BGB");
        Assert.DoesNotContain("</script>", json);
        Assert.Contains("\"@type\":\"Legislation\"", json);
        Assert.Contains("\"isPartOf\"", json);
    }
}
