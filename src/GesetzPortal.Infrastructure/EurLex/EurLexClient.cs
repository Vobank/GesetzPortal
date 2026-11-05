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
