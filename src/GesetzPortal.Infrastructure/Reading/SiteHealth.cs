using GesetzPortal.Infrastructure.Persistence;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>Проверка здоровья сайта (D31, адрес /health): база отвечает. Без подробностей наружу.</summary>
public sealed class SiteHealth(GesetzPortalDbContext db)
{
    public async Task<bool> DatabaseAvailableAsync(CancellationToken ct)
    {
        try { return await db.Database.CanConnectAsync(ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { return false; }
    }
}
