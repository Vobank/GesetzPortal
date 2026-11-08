using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace GesetzPortal.Ai.Consultation;

/// <summary>Ответ языковой модели.</summary>
/// <param name="StopReason">Почему модель остановилась: "stop", "length", "refusal" …</param>
public sealed record ChatReply(string Text, int? InputTokens, int? OutputTokens, TimeSpan Duration, string? StopReason);

/// <summary>Языковая модель для консультации: локальная (Ollama) или через API (Anthropic).</summary>
public interface IChatModel
{
    /// <summary>"ollama:gemma4:12b", "anthropic:claude-opus-5-5".</summary>
    string Name { get; }

    Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct);
}

/// <summary>Открытая модель через Ollama: POST /api/chat (без потоковой передачи).</summary>
public sealed class OllamaChatModel(HttpClient http, ConsultationOptions options) : IChatModel
{
    public string Name => $"ollama:{options.Model}";

    public static HttpClient CreateHttpClient(ConsultationOptions options) =>
        new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(10), ConnectTimeout = TimeSpan.FromSeconds(2) })
        {
            BaseAddress = new Uri(options.Endpoint.TrimEnd('/') + "/"),
            // Первый запрос загружает модель в видеопамять; длинный ответ на процессоре — минуты
            Timeout = TimeSpan.FromMinutes(15),
        };

    public async Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var request = new ChatRequest(
            options.Model,
            [new Message("system", system), new Message("user", user)],
            Stream: false,
            ThinkValue(options.Think),
            new ChatOptions(options.ContextTokens, options.Temperature, options.MaxAnswerTokens),
            options.KeepAlive);

        using var response = await http.PostAsJsonAsync("api/chat", request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            // Не больше 200 знаков ответа: в нём может оказаться часть запроса (проверка безопасности 08.11.2026)
            throw new HttpRequestException($"Ollama ответила {(int)response.StatusCode}: {(body.Length > 200 ? body[..200] + "…" : body)}");
        }

        var result = await response.Content.ReadFromJsonAsync<ChatResponse>(ct)
            ?? throw new InvalidOperationException("Пустой ответ Ollama.");
        return new ChatReply(result.Message?.Content ?? "", result.PromptEvalCount, result.EvalCount,
            stopwatch.Elapsed, result.DoneReason);
    }

    /// <summary>
    /// Режим рассуждения для Ollama: "false"/"true" — обычные модели (Qwen, gemma);
    /// "low"/"medium"/"high" — gpt-oss, у которой рассуждение не отключается, а только регулируется.
    /// </summary>
    public static object ThinkValue(string think) => think.Trim().ToLowerInvariant() switch
    {
        "false" or "" => false,
        "true" => true,
        var level => level,
    };

    private sealed record Message([property: JsonPropertyName("role")] string Role, [property: JsonPropertyName("content")] string Content);

    private sealed record ChatOptions(
        [property: JsonPropertyName("num_ctx")] int NumCtx,
        [property: JsonPropertyName("temperature")] double Temperature,
        [property: JsonPropertyName("num_predict")] int NumPredict);

    private sealed record ChatRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("messages")] IReadOnlyList<Message> Messages,
        [property: JsonPropertyName("stream")] bool Stream,
        [property: JsonPropertyName("think")] object Think,
        [property: JsonPropertyName("options")] ChatOptions Options,
        [property: JsonPropertyName("keep_alive"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? KeepAlive);

    private sealed record ChatResponse(
        [property: JsonPropertyName("message")] Message? Message,
        [property: JsonPropertyName("prompt_eval_count")] int? PromptEvalCount,
        [property: JsonPropertyName("eval_count")] int? EvalCount,
        [property: JsonPropertyName("done_reason")] string? DoneReason);
}
