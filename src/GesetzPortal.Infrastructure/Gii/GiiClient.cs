using System.IO.Compression;
using System.Net;
using System.Xml;
using System.Xml.Linq;

namespace GesetzPortal.Infrastructure.Gii;

/// <param name="Slug">Адрес закона на сайте: "bgb".</param>
public sealed record GiiTocEntry(string Slug, string Title);

/// <summary>
/// Скачивание с gesetze-im-internet.de: список всех законов (gii-toc.xml)
/// и XML отдельного закона (&lt;slug&gt;/xml.zip).
/// </summary>
public sealed class GiiClient(HttpClient http)
{
    public static readonly Uri BaseAddress = new("https://www.gesetze-im-internet.de/");

    public static HttpClient CreateHttpClient() =>
        new(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            AutomaticDecompression = DecompressionMethods.All,
        })
        {
            BaseAddress = BaseAddress,
            Timeout = TimeSpan.FromMinutes(3),
            DefaultRequestHeaders = { { "User-Agent", "GesetzPortal-Importer/1.0" } },
        };

    /// <summary>Список всех законов, опубликованных на сайте (около 6500).</summary>
    public async Task<IReadOnlyList<GiiTocEntry>> GetTableOfContentsAsync(CancellationToken ct)
    {
        await using var stream = await http.GetStreamAsync("gii-toc.xml", ct);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, Async = true });
        var doc = await XDocument.LoadAsync(reader, LoadOptions.None, ct);

        return doc.Root?.Elements("item")
            .Select(item => (Link: item.Element("link")?.Value, Title: item.Element("title")?.Value?.Trim() ?? ""))
            .Select(x => (Slug: SlugFromLink(x.Link), x.Title))
            .Where(x => x.Slug is not null)
            .Select(x => new GiiTocEntry(x.Slug!, x.Title))
            .DistinctBy(x => x.Slug)
            .ToList() ?? [];
    }

    /// <summary>XML закона в виде байтов. null — такого закона на сайте нет.</summary>
    public async Task<byte[]?> DownloadLawXmlAsync(string slug, CancellationToken ct)
    {
        using var response = await http.GetAsync($"{Uri.EscapeDataString(slug)}/xml.zip", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();

        var zipBytes = await response.Content.ReadAsByteArrayAsync(ct);
        using var zip = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);

        // В архиве один XML и иногда картинки для приложений
        var entry = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException($"В архиве закона '{slug}' нет XML-файла.");

        await using var entryStream = entry.Open();
        using var result = new MemoryStream();
        await entryStream.CopyToAsync(result, ct);
        return result.ToArray();
    }

    /// <summary>"http://www.gesetze-im-internet.de/bgb/xml.zip" → "bgb".</summary>
    public static string? SlugFromLink(string? link)
    {
        if (!Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var uri)) return null;
        var segments = uri.AbsolutePath.Trim('/').Split('/');
        return segments.Length >= 2 && segments[^1].Equals("xml.zip", StringComparison.OrdinalIgnoreCase)
            ? segments[^2]
            : null;
    }
}
