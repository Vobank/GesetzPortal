using GesetzPortal.Infrastructure.Reading;

namespace GesetzPortal.Web.Localization;

/// <summary>
/// Дата состояния текстов для подвала и главной (D12: «числа и дата — из базы»). Значение хранится 10 минут — меняется
/// оно раз в сутки, после импорта; подвал есть на каждой странице, и запрос к базе на каждую страницу не нужен.
/// Своя область (scope) — служба одна на весь сайт.
/// </summary>
public sealed class SiteFacts(IServiceScopeFactory scopes, TimeProvider time)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private readonly SemaphoreSlim _lock = new(1, 1);
    private (DateTimeOffset? Value, DateTimeOffset LoadedAt)? _lastUpdate;

    public async Task<DateTimeOffset?> LastUpdateAsync(CancellationToken ct)
    {
        if (_lastUpdate is { } cached && time.GetUtcNow() - cached.LoadedAt < Lifetime) return cached.Value;
        await _lock.WaitAsync(ct);
        try
        {
            if (_lastUpdate is { } again && time.GetUtcNow() - again.LoadedAt < Lifetime) return again.Value;
            using var scope = scopes.CreateScope();
            var value = await scope.ServiceProvider.GetRequiredService<LawReader>().GetLastUpdateAsync(ct);
            _lastUpdate = (value, time.GetUtcNow());
            return value;
        }
        finally
        {
            _lock.Release();
        }
    }
}
