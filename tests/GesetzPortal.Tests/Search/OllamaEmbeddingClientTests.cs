using System.Net;
using System.Text;
using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Tests.Search;

/// <summary>Запрос к Ollama: число потоков передаётся, только если задано (D40).</summary>
public class OllamaEmbeddingClientTests
{
    private sealed class Capture : HttpMessageHandler
    {
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Body = await request.Content!.ReadAsStringAsync(ct);
            var vector = string.Join(',', Enumerable.Repeat("0.1", 1024));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($"{{\"embeddings\":[[{vector}]]}}", Encoding.UTF8, "application/json"),
            };
        }
    }

    private static async Task<string> RequestBody(int? threads)
    {
        var capture = new Capture();
        var http = new HttpClient(capture) { BaseAddress = new Uri("http://ollama:11434/") };
        await new OllamaEmbeddingClient(http, new EmbeddingOptions { NumThreads = threads }).EmbedAsync(["Mietminderung"], CancellationToken.None);
        return capture.Body;
    }

    [Fact]
    public async Task Thread_count_is_sent_only_when_configured()
    {
        Assert.DoesNotContain("num_thread", await RequestBody(null));
        Assert.Contains("\"options\":{\"num_thread\":4}", await RequestBody(4));
    }
}
