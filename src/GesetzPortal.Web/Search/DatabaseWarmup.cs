using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Search;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GesetzPortal.Web.Search;

/// <summary>
/// Прогрев базы при запуске сайта (D49a, решение владельца 06.11.2026): после перезапуска базы первые поиски шли 1–8 с,
/// пока индексы читались с диска (индекс векторов 2,2 ГБ). <c>pg_prewarm(…, 'read')</c> в фоне читает индексы и таблицы
/// поиска в кэш системы — запуск сайта не задерживается. Включается настройкой <see cref="SearchOptions.PrewarmOnStart"/>
/// (на сервере — да, на компьютере разработки и в тестах — нет). Расширение — миграция PgPrewarm.
/// </summary>
public sealed class DatabaseWarmup(IServiceScopeFactory scopes, SearchOptions options, ILogger<DatabaseWarmup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.PrewarmOnStart) return;
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<GesetzPortalDbContext>();
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            if (await DatabasePrewarm.RunAsync(db, stoppingToken) is not { } megabytes)
            {
                logger.LogWarning("Прогрев базы пропущен: нет расширения pg_prewarm (миграция PgPrewarm)");
                return;
            }
            // Один пробный поиск (по-немецки и по-русски): первая компиляция запросов, словари и опечатки — до первого посетителя
            var search = scope.ServiceProvider.GetRequiredService<LawSearch>();
            await search.SearchAsync("Kündigung der Mietwohnung durch den Vermieter", 20, stoppingToken, allowRewrite: false);
            await search.SearchAsync("хозяин повышает плату за квартиру", 20, stoppingToken, allowRewrite: false);
            logger.LogInformation("База прогрета: {Megabytes} МБ индексов и таблиц поиска и два пробных поиска за {Seconds:F0} с",
                megabytes, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Прогрев базы не удался ({Error}) — поиск работает, первые запросы медленнее", ex.Message);
        }
    }
}
