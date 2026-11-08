using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>Настройки из секции "Embeddings" (решение S1: bge-m3 через Ollama).</summary>
public sealed class EmbeddingOptions
{
    public const string Section = "Embeddings";

    /// <summary>false — смысловой поиск и расчёт векторов выключены (остаётся поиск по словам).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Адрес Ollama (контейнер gesetzportal-ollama из docker-compose.yml).</summary>
    public string Endpoint { get; set; } = "http://127.0.0.1:11434";

    public string Model { get; set; } = "bge-m3";

    /// <summary>Сколько абзацев отправлять за один запрос при расчёте векторов.</summary>
    public int BatchSize { get; set; } = 16;

    /// <summary>Длинные абзацы (таблицы, приложения) обрезаются: смысл задаёт начало, а расчёт быстрее.</summary>
    public int MaxChars { get; set; } = 4000;

    /// <summary>
    /// true — векторы для абзацев всех загруженных законов, false — только ядра консультации
    /// (<see cref="GesetzPortal.Core.Laws.Law.IsConsultationEnabled"/>). Включается разово, например:
    /// dotnet run --project src\GesetzPortal.Importer -- --Embeddings:AllLaws=true
    /// </summary>
    public bool AllLaws { get; set; }

    /// <summary>
    /// Точность индекса HNSW при поиске по всем законам (<c>hnsw.ef_search</c>, 1–1000): сколько кандидатов
    /// просматривать. Замер 02.11.2026 (280 тыс. векторов, 45 вопросов, первые 60 против точного перебора):
    /// 40 — 73 %, 400 — 96 %, 1000 — 98 % при ~25 мс на запрос (точный перебор — 1,6 с). Решение S3a.
    /// </summary>
    public int EfSearch { get; set; } = 1000;

    /// <summary>
    /// Сколько потоков процессора даёт Ollama на один расчёт (<c>num_thread</c>); null — решает Ollama. Ollama берёт число
    /// ядер из /proc/cpuinfo, а не из ограничения контейнера: при квоте 4 ядра на машине с 16 она запускает 16 потоков, и один
    /// вектор считается 8,8 с вместо 0,04 с (замер 04.11.2026, D40). На сервере — число ядер, отданных Ollama.
    /// </summary>
    public int? NumThreads { get; set; }

    /// <summary>
    /// Сколько Ollama держит модель в памяти после запроса (<c>keep_alive</c>): "-1" — всегда, "10m" — 10 минут; null —
    /// по умолчанию Ollama (5 минут, потом выгружает, и следующий поиск ждёт загрузки ~4,5 с). На сервере — "-1"
    /// (задание владельца 06.11.2026); на компьютере разработки — по умолчанию, чтобы видеокарта освобождалась для gemma.
    /// </summary>
    public string? KeepAlive { get; set; }

    /// <summary>Прогреть модель при запуске сайта (EmbeddingWarmup в проекте сайта): первый поиск не ждёт загрузки.</summary>
    public bool WarmUpOnStart { get; set; } = true;
}

/// <summary>Превращает тексты в векторы (эмбеддинги) для смыслового поиска.</summary>
public interface IEmbeddingClient
{
    string Model { get; }

    Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct);
}

/// <summary>
/// Эмбеддинги через Ollama: POST /api/embed. HttpClient создаётся вручную, как для GII (решение T7).
/// </summary>
public sealed class OllamaEmbeddingClient(HttpClient http, EmbeddingOptions options) : IEmbeddingClient
{
    public string Model => options.Model;

    public static HttpClient CreateHttpClient(EmbeddingOptions options) =>
        // Короткое ожидание подключения: Ollama работает рядом; если она выключена, Windows иначе
        // ждёт ~2 с на каждый отказ в соединении
        new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(10), ConnectTimeout = TimeSpan.FromSeconds(1) })
        {
            BaseAddress = new Uri(options.Endpoint.TrimEnd('/') + "/"),
            // Первый запрос загружает модель в память — это может занять до минуты
            Timeout = TimeSpan.FromMinutes(5),
        };

    public async Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct)
    {
        if (texts.Count == 0) return [];

        using var response = await http.PostAsJsonAsync("api/embed", Request(options, texts), ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException(
                $"Ollama ответила {(int)response.StatusCode}: {(body.Length > 200 ? body[..200] + "…" : body)}. Запущен ли контейнер и скачана ли модель {options.Model}?");
        }

        var result = await response.Content.ReadFromJsonAsync<EmbedResponse>(ct)
            ?? throw new InvalidOperationException("Пустой ответ Ollama.");
        if (result.Embeddings.Count != texts.Count)
            throw new InvalidOperationException($"Ollama вернула {result.Embeddings.Count} векторов вместо {texts.Count}.");
        if (result.Embeddings.Any(e => e.Length != SubsectionEmbedding.Dimensions))
            throw new InvalidOperationException(
                $"Размер вектора модели {options.Model} не {SubsectionEmbedding.Dimensions} — нужна другая колонка в базе.");
        return result.Embeddings;
    }

    /// <summary>Тело запроса /api/embed (открыто для теста: keep_alive и num_thread попадают в запрос).</summary>
    public static object Request(EmbeddingOptions options, IReadOnlyList<string> texts) =>
        new EmbedRequest(options.Model, texts, Truncate: true,
            options.NumThreads is { } threads ? new EmbedRequestOptions(threads) : null,
            KeepAlive(options.KeepAlive));

    /// <summary>"-1" и другие числа Ollama принимает числом (секунды), "10m" — строкой длительности.</summary>
    private static object? KeepAlive(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : int.TryParse(value, out var seconds) ? seconds : value;

    private sealed record EmbedRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("input")] IReadOnlyList<string> Input,
        [property: JsonPropertyName("truncate")] bool Truncate,
        [property: JsonPropertyName("options"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EmbedRequestOptions? Options = null,
        [property: JsonPropertyName("keep_alive"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? KeepAlive = null);

    private sealed record EmbedRequestOptions([property: JsonPropertyName("num_thread")] int NumThread);

    private sealed record EmbedResponse([property: JsonPropertyName("embeddings")] List<float[]> Embeddings);
}
