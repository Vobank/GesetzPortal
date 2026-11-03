using System.Text;
using System.Text.Json;
using GesetzPortal.Infrastructure.Reading;
using GesetzPortal.Web.Localization;

namespace GesetzPortal.Web.Consultation;

/// <summary>
/// Подготовка к поисковикам (задание владельца 04.11.2026, D33) — **по умолчанию выключена**: сайт не запущен. Пока
/// <see cref="IndexingEnabled"/> = false: на каждом ответе <c>X-Robots-Tag: noindex, nofollow</c> и мета-тег robots,
/// robots.txt запрещает всё, sitemap — «не найдено». Включение — настройкой <c>Seo:IndexingEnabled</c>.
/// </summary>
public sealed class SeoOptions
{
    public const string Section = "Seo";

    public bool IndexingEnabled { get; set; }

    /// <summary>Адрес сайта для sitemap («https://example.de»); пусто — по запросу.</summary>
    public string PublicBaseUrl { get; set; } = "";
}

public static class Seo
{
    /// <summary>Адресов в одном файле sitemap (предел протокола — 50 000).</summary>
    public const int SitemapChunk = 40_000;

    /// <summary>robots.txt: выключено — всё запрещено; включено — без поиска, ответа, сообщений об ошибке, с sitemap.</summary>
    public static string RobotsTxt(bool enabled, string baseUrl) => enabled
        ? "User-agent: *\nDisallow: /*/suche\nDisallow: /*/suchen\nDisallow: /*/frage\nDisallow: /*/fehler\nDisallow: /sprache/\n" +
          $"Sitemap: {baseUrl.TrimEnd('/')}/sitemap.xml\n"
        : "User-agent: *\nDisallow: /\n";

    /// <summary>Все адреса для sitemap: главная, «Все законы», глоссарий, законы и нормы — на видимых языках.</summary>
    public static List<string> Urls(IReadOnlyList<SitemapReader.Entry> entries, IEnumerable<string> languages)
    {
        var result = new List<string>();
        foreach (var lang in languages)
        {
            result.Add($"/{lang}");
            result.Add($"/{lang}/gesetze");
            result.Add($"/{lang}/glossar");
            foreach (var e in entries)
                result.Add(e.Segment is null ? $"/{lang}/gesetze/{e.LawSlug}" : $"/{lang}/gesetze/{e.LawSlug}/{Uri.EscapeDataString(e.Segment)}");
        }
        return result;
    }

    public static string SitemapIndex(string baseUrl, int parts)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<sitemapindex xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");
        for (var i = 1; i <= parts; i++) sb.Append($"  <sitemap><loc>{baseUrl.TrimEnd('/')}/sitemap-{i}.xml</loc></sitemap>\n");
        return sb.Append("</sitemapindex>\n").ToString();
    }

    public static string Sitemap(string baseUrl, IEnumerable<string> paths)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");
        foreach (var p in paths) sb.Append("  <url><loc>").Append(System.Security.SecurityElement.Escape(baseUrl.TrimEnd('/') + p)).Append("</loc></url>\n");
        return sb.Append("</urlset>\n").ToString();
    }

    /// <summary>Разметка schema.org Legislation (закон или норма) — JSON-LD; «&lt;» экранируется, тег script не закрыть.</summary>
    public static string LegislationJsonLd(string name, string identifier, string url, string? lawName = null, string? lawIdentifier = null,
        DateOnly? date = null)
    {
        var data = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Legislation",
            ["name"] = name,
            ["legislationIdentifier"] = identifier,
            ["legislationJurisdiction"] = "DE",
            ["inLanguage"] = "de",
            ["url"] = url,
        };
        if (date is { } d) data["legislationDate"] = d.ToString("yyyy-MM-dd");
        if (lawName is not null)
            data["isPartOf"] = new Dictionary<string, object?> { ["@type"] = "Legislation", ["name"] = lawName, ["legislationIdentifier"] = lawIdentifier };
        return JsonSerializer.Serialize(data);   // кодировщик по умолчанию экранирует < > & как < …
    }

    /// <summary>Тег целиком: Razor не выводит &lt;script&gt; внутри компонента. JSON уже экранирован (&lt; → <).</summary>
    public static string JsonLdScript(string json) => $"<script type=\"application/ld+json\">{json}</script>";

    public static void Map(WebApplication app, SeoOptions options, VisibleLanguages visible)
    {
        // Пока индексация выключена — запрет на каждом ответе (и на файлах, и на страницах)
        if (!options.IndexingEnabled)
            app.Use(async (context, next) =>
            {
                context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                await next();
            });

        string BaseUrl(HttpContext c) => options.PublicBaseUrl is { Length: > 0 } u ? u : $"{c.Request.Scheme}://{c.Request.Host}";

        app.MapGet("/robots.txt", (HttpContext c) => Results.Text(RobotsTxt(options.IndexingEnabled, BaseUrl(c)), "text/plain"));

        List<string>? cache = null;
        DateTimeOffset built = default;
        async Task<List<string>> UrlsAsync(SitemapReader reader, CancellationToken ct)
        {
            if (cache is null || DateTimeOffset.UtcNow - built > TimeSpan.FromHours(12))
            {
                cache = Urls(await reader.GetAsync(ct), visible.All.Select(l => l.Code));
                built = DateTimeOffset.UtcNow;
            }
            return cache;
        }

        app.MapGet("/sitemap.xml", async (HttpContext c, SitemapReader reader) =>
        {
            if (!options.IndexingEnabled) return Results.NotFound();
            var urls = await UrlsAsync(reader, c.RequestAborted);
            return Results.Text(SitemapIndex(BaseUrl(c), (urls.Count + SitemapChunk - 1) / SitemapChunk), "application/xml");
        });
        app.MapGet("/sitemap-{part:int}.xml", async (int part, HttpContext c, SitemapReader reader) =>
        {
            if (!options.IndexingEnabled) return Results.NotFound();
            var urls = await UrlsAsync(reader, c.RequestAborted);
            var chunk = urls.Skip((part - 1) * SitemapChunk).Take(SitemapChunk).ToList();
            return part < 1 || chunk.Count == 0 ? Results.NotFound() : Results.Text(Sitemap(BaseUrl(c), chunk), "application/xml");
        });
    }
}
