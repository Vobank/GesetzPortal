using System.Net;
using System.Net.Http.Headers;

namespace GesetzPortal.Infrastructure.EurLex;

/// <summary>
/// Скачивание актов ЕС (D45). Сайт EUR-Lex закрыт от программ проверкой браузера (ответ 202 без текста), поэтому текст
/// берётся из хранилища Cellar Бюро публикаций ЕС — того же источника, из которого его показывает EUR-Lex:
/// <c>http://publications.europa.eu/resource/celex/{CELEX}</c>, формат XHTML, язык — немецкий. Только чтение.
/// </summary>
public sealed class EurLexClient(HttpClient http)
{
    public static HttpClient CreateHttpClient()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            AutomaticDecompression = DecompressionMethods.All,
            AllowAutoRedirect = true,
        })
        { Timeout = TimeSpan.FromMinutes(3) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GesetzPortal-Import/1.0");
        return client;
    }

    /// <summary>
    /// Все документы акта в Бюро публикаций (D45b): сам акт («32024R1348»), исправления на любых языках («32024R1348R(01)»)
    /// и сводные редакции («02024R1348-20260227») — через открытый SPARQL Бюро публикаций. Сортировка — по номеру.
    /// </summary>
    public async Task<IReadOnlyList<string>> QueryVersionsAsync(string celex, CancellationToken ct)
    {
        var key = celex[1..];   // «2024R1348»
        var query = "PREFIX cdm: <http://publications.europa.eu/ontology/cdm#> SELECT DISTINCT ?celex WHERE { "
            + "?w cdm:resource_legal_id_celex ?celex . "
            + $"FILTER(STRSTARTS(STR(?celex), \"3{key}\") || STRSTARTS(STR(?celex), \"0{key}-\")) }}";
        using var request = new HttpRequestMessage(HttpMethod.Get,
            "https://publications.europa.eu/webapi/rdf/sparql?query=" + Uri.EscapeDataString(query));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/csv"));
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var csv = await response.Content.ReadAsStringAsync(ct);
        return [.. csv.Split('\n').Skip(1).Select(l => l.Trim().Trim('"')).Where(l => l.Length > 0)
            .Where(c => c == "3" + key || c.StartsWith($"3{key}R(", StringComparison.Ordinal) || c.StartsWith($"3{key}L(", StringComparison.Ordinal)
                || c.StartsWith($"0{key}-", StringComparison.Ordinal))
            .Distinct().Order(StringComparer.Ordinal)];
    }

    /// <summary>Последняя сводная редакция («02024R1348-20260227»); null — сводных нет.</summary>
    public static string? LatestConsolidated(IEnumerable<string> versions) =>
        versions.Where(v => v.StartsWith('0')).OrderBy(v => v[^8..], StringComparer.Ordinal).LastOrDefault();

    /// <summary>Исправления акта («…R(01)»), по порядку.</summary>
    public static IReadOnlyList<string> Corrigenda(IEnumerable<string> versions) =>
        [.. versions.Where(v => v.StartsWith('3') && v.Contains('(')).Order(StringComparer.Ordinal)];

    /// <summary>XHTML акта на немецком; null — акта нет.</summary>
    public async Task<byte[]?> DownloadXhtmlAsync(string celex, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://publications.europa.eu/resource/celex/{Uri.EscapeDataString(celex)}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xhtml+xml"));
        request.Headers.AcceptLanguage.Add(new StringWithQualityHeaderValue("deu"));
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(ct);
    }
}
