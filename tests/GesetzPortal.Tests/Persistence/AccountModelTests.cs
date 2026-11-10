using GesetzPortal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GesetzPortal.Tests.Persistence;

/// <summary>
/// Модель базы с аккаунтами Identity (D73) одна и та же — у сайта (настройка схемы Identity версии 3) и у импорта и
/// проверок (без настроек Identity): иначе миграции и запросы расходились бы со схемой базы.
/// </summary>
public class AccountModelTests
{
    private static GesetzPortalDbContext Context(IServiceProvider? services)
    {
        var builder = new DbContextOptionsBuilder<GesetzPortalDbContext>().UseNpgsql("Host=localhost", o => o.UseVector());
        if (services is not null) builder.UseApplicationServiceProvider(services);
        return new GesetzPortalDbContext(builder.Options);
    }

    [Fact]
    public void Model_matches_the_migrations_with_and_without_identity_settings()
    {
        var site = new ServiceCollection().AddOptions()
            .Configure<IdentityOptions>(o => o.Stores.SchemaVersion = IdentitySchemaVersions.Version3).BuildServiceProvider();
        using var withSettings = Context(site);
        using var without = Context(null);
        Assert.False(withSettings.Database.HasPendingModelChanges(), "модель сайта расходится с миграциями");
        Assert.False(without.Database.HasPendingModelChanges(), "модель импорта и проверок расходится с миграциями");
    }
}
