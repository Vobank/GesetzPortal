using System.Diagnostics;
using Anthropic;
using Anthropic.Models.Messages;

namespace GesetzPortal.Ai.Consultation;

/// <summary>
/// Claude через Anthropic API (платно). Ключ — только переменная окружения GESETZPORTAL_ANTHROPIC_API_KEY (D35),
/// не в репозитории. Включается настройкой Consultation:Provider = "Anthropic" — только с согласия владельца.
/// </summary>
/// <remarks>
/// Отказ по фильтрам безопасности приходит как <c>stop_reason = "refusal"</c> (у Opus 5.5 — классификаторы bio, cyber,
/// reasoning_extraction); запасная модель — своя, <see cref="FallbackChatModel"/>: серверный маршрут API (fallbacks)
/// описан для Claude Fable 5.1, не для Opus 5.5 (документация на 07.11.2026). Ошибки SDK превращаются в
/// <see cref="ChatModelUnavailableException"/> — страница показывает «Сервис недоступен»; 429 и 5xx SDK уже повторил сам.
/// </remarks>
public sealed class AnthropicChatModel(ConsultationOptions options) : IChatModel
{
    // Клиент создаётся при первом вызове: без ключа сайт и проба на Ollama работают
    // Ключ передаётся явно — тогда SDK не читает ANTHROPIC_API_KEY и другие переменные окружения (D35)
    private readonly Lazy<AnthropicClient> _client = new(() => new AnthropicClient { ApiKey = AnthropicApiKey.Require() });

    public string Name => $"anthropic:{options.Model}";

    public async Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        Message response;
        try
        {
            response = await CreateAsync(system, user, ct);
        }
        catch (Anthropic.Exceptions.AnthropicRateLimitException ex) { throw new ChatModelUnavailableException($"{Name}: 429", transient: true, ex); }
        catch (Anthropic.Exceptions.Anthropic5xxException ex) { throw new ChatModelUnavailableException($"{Name}: 5xx", transient: true, ex); }
        catch (Anthropic.Exceptions.AnthropicApiException ex) { throw new ChatModelUnavailableException($"{Name}: {ex.Message}", transient: false, ex); }

        var text = string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        var stopReason = response.StopReason?.ToString();
        return new ChatReply(text, (int?)response.Usage.InputTokens, (int?)response.Usage.OutputTokens, stopwatch.Elapsed, stopReason);
    }

    private Task<Message> CreateAsync(string system, string user, CancellationToken ct) =>
        _client.Value.Messages.Create(new MessageCreateParams
        {
            Model = options.Model,
            // Рассуждение модели (adaptive thinking) тоже входит в max_tokens
            MaxTokens = 16000,
            System = system,
            OutputConfig = new OutputConfig { Effort = ParseEffort(options.Effort) },
            Messages = [new UserMessageParam { Content = user }],
        }, cancellationToken: ct);

    private static Effort ParseEffort(string value) => value.Trim().ToLowerInvariant() switch
    {
        "low" => Effort.Low,
        "high" => Effort.High,
        "max" => Effort.Max,
        _ => Effort.Medium,
    };
}
