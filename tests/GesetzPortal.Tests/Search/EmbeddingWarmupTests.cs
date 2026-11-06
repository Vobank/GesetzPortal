using System.Text.Json;
using GesetzPortal.Infrastructure.Search;
using GesetzPortal.Web.Search;
using Microsoft.Extensions.Logging.Abstractions;

namespace GesetzPortal.Tests.Search;

/// <summary>Модель векторов — постоянно в памяти и прогрета при запуске (задание владельца 06.11.2026, D49).</summary>
public class EmbeddingWarmupTests
{
    private static JsonElement Body(EmbeddingOptions o) =>
        JsonDocument.Parse(JsonSerializer.Serialize(OllamaEmbeddingClient.Request(o, ["x"]))).RootElement;

    [Fact]
    public void Keep_alive_goes_into_the_request()
    {
        Assert.Equal(-1, Body(new EmbeddingOptions { KeepAlive = "-1" }).GetProperty("keep_alive").GetInt32());
        Assert.Equal("10m", Body(new EmbeddingOptions { KeepAlive = "10m" }).GetProperty("keep_alive").GetString());
        Assert.False(Body(new EmbeddingOptions()).TryGetProperty("keep_alive", out _)); // по умолчанию — решает Ollama
        Assert.Equal(4, Body(new EmbeddingOptions { NumThreads = 4 }).GetProperty("options").GetProperty("num_thread").GetInt32());
    }

    private sealed class FlakyClient(int failures) : IEmbeddingClient
    {
        public int Calls { get; private set; }
        public string Model => "bge-m3";

        public Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct)
        {
            Calls++;
            if (Calls <= failures) throw new HttpRequestException("Ollama ещё не запущена");
            return Task.FromResult<IReadOnlyList<float[]>>([new float[1024]]);
        }
    }

    [Fact]
    public async Task Warm_up_retries_until_ollama_answers()
    {
        var client = new FlakyClient(failures: 2);
        var warmup = new EmbeddingWarmup(client, new EmbeddingOptions(), NullLogger<EmbeddingWarmup>.Instance) { RetryDelay = TimeSpan.Zero };
        Assert.Equal(3, await warmup.WarmUpAsync(CancellationToken.None));
        Assert.Equal(3, client.Calls);
    }

    [Fact]
    public async Task Warm_up_gives_up_without_blocking_forever()
    {
        var client = new FlakyClient(failures: int.MaxValue);
        var warmup = new EmbeddingWarmup(client, new EmbeddingOptions(), NullLogger<EmbeddingWarmup>.Instance) { RetryDelay = TimeSpan.Zero };
        Assert.Equal(0, await warmup.WarmUpAsync(CancellationToken.None));
        Assert.Equal(EmbeddingWarmup.MaxAttempts, client.Calls);
    }

    [Fact]
    public void Production_keeps_the_model_in_memory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "src", "GesetzPortal.Web", "appsettings.Production.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        Assert.Equal("-1", json.RootElement.GetProperty("Embeddings").GetProperty("KeepAlive").GetString());
        Assert.Contains("OLLAMA_KEEP_ALIVE: \"-1\"", File.ReadAllText(Path.Combine(dir.FullName, "deploy", "docker-compose.prod.yml")));
    }
}
