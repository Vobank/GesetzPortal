using GesetzPortal.Infrastructure.Cases;

namespace GesetzPortal.Web.Cases;

/// <summary>
/// Удаление «дел», у которых последний вопрос старше срока хранения (Q28; packages.json: caseRetentionMonths — 3 месяца):
/// при запуске и затем раз в 6 часов. Удаляется дело целиком, без восстановления.
/// </summary>
public sealed class CaseCleanupService(IServiceScopeFactory scopes, ILogger<CaseCleanupService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var removed = await scope.ServiceProvider.GetRequiredService<CaseStore>().DeleteExpiredAsync(stoppingToken);
                if (removed > 0) logger.LogInformation("Удалено дел по сроку хранения: {Count}", removed);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("Очистка дел не удалась: {Error}", ex.GetType().Name);
            }
            try { await Task.Delay(Interval, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }
}
