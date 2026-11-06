using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using GesetzPortal.Infrastructure.Search;

namespace GesetzPortal.Web.Search;

/// <summary>
/// Прогрев модели векторов при запуске сайта (задание владельца 06.11.2026): на репетиции сервера первый поиск ждал 4,5 с,
/// пока Ollama загружала bge-m3. Один короткий расчёт в фоне, запуск сайта не задерживается; если Ollama ещё не готова —
/// повтор через <see cref="RetryDelay"/>, до <see cref="MaxAttempts"/> раз. Вместе с <see cref="EmbeddingOptions.KeepAlive"/> = "-1"
/// модель остаётся в памяти постоянно.
/// </summary>
public sealed class EmbeddingWarmup(IEmbeddingClient client, EmbeddingOptions options, ILogger<EmbeddingWarmup> logger) : BackgroundService
{
    public const int MaxAttempts = 30;
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled || !options.WarmUpOnStart) return;
        await WarmUpAsync(stoppingToken);
    }

    /// <returns>С какой попытки удалось (0 — не удалось).</returns>
    public async Task<int> WarmUpAsync(CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxAttempts && !ct.IsCancellationRequested; attempt++)
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                await client.EmbedAsync(["Kündigung der Mietwohnung"], ct);
                logger.LogInformation("Модель векторов {Model} прогрета за {Seconds:F1} с (попытка {Attempt}), держать в памяти: {KeepAlive}",
                    options.Model, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds, attempt, options.KeepAlive ?? "по умолчанию Ollama");
                return attempt;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogWarning("Прогрев модели векторов: попытка {Attempt} из {Max} не удалась ({Error}), повтор через {Delay} с",
                    attempt, MaxAttempts, ex.Message, RetryDelay.TotalSeconds);
                try { await Task.Delay(RetryDelay, ct); } catch (OperationCanceledException) { return 0; }
            }
        }
        return 0;
    }
}
