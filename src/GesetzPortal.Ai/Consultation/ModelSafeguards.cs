using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace GesetzPortal.Ai.Consultation;

/// <summary>
/// Модель недоступна (сбой API, перегрузка, дневной предел расходов). Наследует <see cref="InvalidOperationException"/> —
/// страница вопроса показывает «Сервис сейчас недоступен» (шаг f выходных 07.11.2026: раньше ошибки SDK Anthropic не
/// ловились и страница падала).
/// </summary>
/// <param name="Transient">Временный сбой (перегрузка, 5xx, сеть, таймаут) — можно попробовать запасную модель.</param>
public class ChatModelUnavailableException(string message, bool transient, Exception? inner = null)
    : InvalidOperationException(message, inner)
{
    public bool Transient { get; } = transient;
}

/// <summary>Дневной предел расходов на консультацию исчерпан — до полуночи по Берлину модель не вызывается.</summary>
public sealed class ConsultationBudgetExceededException(decimal spentUsd, decimal limitUsd)
    : ChatModelUnavailableException($"Дневной предел расходов на консультацию исчерпан: ${spentUsd:F2} из ${limitUsd:F2}.", transient: false)
{
    public decimal SpentUsd { get; } = spentUsd;
    public decimal LimitUsd { get; } = limitUsd;
}

/// <summary>
/// Запасная модель (шаг f выходных 07.11.2026, план «консультация»): если основная модель отказала по фильтрам
/// безопасности (<c>stop_reason = "refusal"</c>; у Claude Opus 5.5 — классификаторы bio, cyber, reasoning_extraction) или
/// временно недоступна (перегрузка, 5xx, сеть, таймаут), тот же запрос один раз отправляется запасной модели. Отмена
/// пользователем, постоянные ошибки (неверный запрос, ключ, оплата) и дневной предел — без запасной модели.
/// Серверный запасной маршрут API (fallbacks) описан для Claude Fable 5.1, не для Opus 5.5, и недоступен на Bedrock —
/// поэтому запасная модель своя, одинаковая для любого поставщика.
/// </summary>
public sealed class FallbackChatModel(IChatModel primary, IChatModel fallback, ILogger? logger = null) : IChatModel
{
    private readonly ILogger _logger = logger ?? NullLogger.Instance;

    public string Name => primary.Name;

    public async Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
    {
        ChatReply? refused = null;
        try
        {
            var reply = await primary.CompleteAsync(system, user, ct);
            if (reply.StopReason != "refusal") return reply;
            refused = reply;
            _logger.LogWarning("Модель {Primary} отказала (refusal) — запасная {Fallback}", primary.Name, fallback.Name);
        }
        catch (Exception ex) when (IsTransient(ex, ct))
        {
            _logger.LogWarning("Модель {Primary} недоступна ({Error}) — запасная {Fallback}", primary.Name, ex.GetType().Name, fallback.Name);
        }

        var second = await fallback.CompleteAsync(system, user, ct);
        // Токены отказа тоже оплачены — для учёта складываем; отвечала запасная модель
        return (refused is null ? second : ConsultationService.Combine(refused, second)) with { AnsweredBy = second.AnsweredBy ?? fallback.Name };
    }

    /// <summary>Временный сбой: можно попробовать другую модель. Отмена пользователем — нет.</summary>
    public static bool IsTransient(Exception ex, CancellationToken ct) => ex switch
    {
        ConsultationBudgetExceededException => false,
        ChatModelUnavailableException u => u.Transient,
        OperationCanceledException => !ct.IsCancellationRequested, // таймаут HttpClient, а не отмена пользователем
        HttpRequestException or TimeoutException => true,
        _ => false,
    };
}

/// <summary>
/// Цены моделей за миллион токенов (вход / выход), долл. США — по документации Claude API на 07.11.2026 (skill
/// claude-api, shared/models.md). Для Haiku 5.5 — цена при запросе до 100 тыс. токенов. Локальные модели — бесплатно.
/// Можно переопределить настройками <see cref="ConsultationOptions.InputPricePerMTok"/> и <see cref="ConsultationOptions.OutputPricePerMTok"/>.
/// </summary>
public static class ModelPrices
{
    public static (decimal Input, decimal Output) For(string modelName) => modelName switch
    {
        _ when modelName.StartsWith("ollama:", StringComparison.Ordinal) => (0m, 0m),
        _ when modelName.Contains("claude-opus-5-5", StringComparison.Ordinal) => (4m, 20m),
        _ when modelName.Contains("claude-sonnet-5-5", StringComparison.Ordinal) => (2m, 10m),
        _ when modelName.Contains("claude-haiku-5-5", StringComparison.Ordinal) => (0.10m, 0.50m),
        // Неизвестная платная модель — по самой дорогой из известных, чтобы предел не оказался мягче
        _ => (10m, 50m),
    };

    public static decimal Cost(ChatReply reply, (decimal Input, decimal Output) price) =>
        ((reply.InputTokens ?? 0) * price.Input + (reply.OutputTokens ?? 0) * price.Output) / 1_000_000m;
}

/// <summary>
/// Дневной расход на консультацию (общий для основной и запасной модели), по дате в Берлине. В памяти: после перезапуска
/// сайта счёт начинается заново — жёсткий предел на месяц стоит в Console (workspace сервера, $5, deploy-plan).
/// </summary>
public sealed class ConsultationBudget(decimal dailyLimitUsd, Func<DateTimeOffset>? now = null)
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
    private readonly Func<DateTimeOffset> _now = now ?? (() => DateTimeOffset.UtcNow);
    private readonly Lock _lock = new();
    private DateOnly _day;
    private decimal _spent;

    public decimal DailyLimitUsd { get; } = dailyLimitUsd;

    /// <summary>Потрачено сегодня (по Берлину).</summary>
    public decimal SpentToday { get { lock (_lock) { Roll(); return _spent; } } }

    /// <summary>Можно ли вызвать модель; 0 — без предела.</summary>
    public void EnsureAvailable()
    {
        if (DailyLimitUsd <= 0) return;
        lock (_lock)
        {
            Roll();
            if (_spent >= DailyLimitUsd) throw new ConsultationBudgetExceededException(_spent, DailyLimitUsd);
        }
    }

    public void Add(decimal usd)
    {
        lock (_lock) { Roll(); _spent += usd; }
    }

    private void Roll()
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_now(), Berlin).DateTime);
        if (today != _day) { _day = today; _spent = 0; }
    }
}

/// <summary>Модель с учётом расходов: перед вызовом — проверка дневного предела, после — стоимость ответа по токенам.</summary>
public sealed class BudgetedChatModel(IChatModel inner, ConsultationBudget budget, (decimal Input, decimal Output) price) : IChatModel
{
    public string Name => inner.Name;

    public async Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
    {
        budget.EnsureAvailable();
        var reply = await inner.CompleteAsync(system, user, ct);
        budget.Add(ModelPrices.Cost(reply, price));
        return reply;
    }
}
