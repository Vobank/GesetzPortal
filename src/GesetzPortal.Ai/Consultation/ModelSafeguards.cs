using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace GesetzPortal.Ai.Consultation;

/// <summary>
/// Модель недоступна (сбой API, перегрузка, дневной предел расходов). Наследует <see cref="InvalidOperationException"/> —
/// страница вопроса показывает «Сервис сейчас недоступен» (шаг f выходных 07.11.2026: раньше ошибки SDK Anthropic не
/// ловились и страница падала).
/// </summary>
/// <param name="Transient">Временный сбой (перегрузка, 5xx, сеть, таймаут), а не постоянная ошибка (ключ, оплата, запрос).</param>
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
/// Дневной расход на консультацию по дате в Берлине. В памяти: после перезапуска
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
