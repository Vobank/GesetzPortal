using GesetzPortal.Infrastructure.Accounts;

namespace GesetzPortal.Web.Accounts;

/// <summary>
/// Раз в сутки (и при запуске): удалить неподтверждённые регистрации старше 7 дней (решение владельца 10.11.2026) и записи
/// о смене e-mail старше 7 дней.
/// </summary>
public sealed class AccountCleanupService(IServiceScopeFactory scopes, ILogger<AccountCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<AccountStore>();
                var removed = await store.DeleteUnconfirmedAsync(stoppingToken);
                if (removed > 0) logger.LogInformation("Удалено неподтверждённых регистраций: {Count}", removed);
                // Прежние адреса после смены e-mail — не дольше 7 дней (ссылка «Это был не я»)
                await store.DeleteOldEmailChangesAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("Очистка неподтверждённых регистраций не удалась: {Error}", ex.GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
