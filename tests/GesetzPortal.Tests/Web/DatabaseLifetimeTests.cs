using GesetzPortal.Infrastructure;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Reading;
using GesetzPortal.Infrastructure.Search;
using GesetzPortal.Tests.Search;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace GesetzPortal.Tests.Web;

/// <summary>
/// Соединение с базой на сайте (W12): Blazor строит макет и страницу одновременно, поэтому у каждого компонента —
/// свой DbContext. Раньше один DbContext на запрос давал «A second operation was started on this context instance».
/// </summary>
public class DatabaseLifetimeTests
{
    private const string Connection =
        "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";

    /// <summary>Те же регистрации, что в Program.cs сайта.</summary>
    private static ServiceProvider SiteServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory, NullLoggerFactory>();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddInfrastructure(Connection, ServiceLifetime.Transient);
        services.AddLawReading(ServiceLifetime.Transient);
        services.AddLawSearch(new EmbeddingOptions(), null, ServiceLifetime.Transient);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    [Fact]
    public void Each_component_in_a_request_gets_its_own_database_context()
    {
        using var provider = SiteServices();
        using var scope = provider.CreateScope();
        // Два компонента одного запроса (макет и страница)
        Assert.NotSame(scope.ServiceProvider.GetRequiredService<GesetzPortalDbContext>(),
            scope.ServiceProvider.GetRequiredService<GesetzPortalDbContext>());
        Assert.NotSame(scope.ServiceProvider.GetRequiredService<LawReader>(),
            scope.ServiceProvider.GetRequiredService<LawReader>());
        Assert.NotSame(scope.ServiceProvider.GetRequiredService<LawSearch>(),
            scope.ServiceProvider.GetRequiredService<LawSearch>());
    }

    [Fact]
    public void Importer_keeps_one_context_per_scope()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(Connection);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.Same(scope.ServiceProvider.GetRequiredService<GesetzPortalDbContext>(),
            scope.ServiceProvider.GetRequiredService<GesetzPortalDbContext>());
    }

    /// <summary>Живая проверка на базе: «макет» и «страница» одного запроса читают одновременно — без ошибки.</summary>
    [SearchQualityFact]
    public async Task Layout_and_page_can_read_at_the_same_time()
    {
        using var provider = SiteServices();
        using var scope = provider.CreateScope();
        for (var i = 0; i < 20; i++)
        {
            var layout = scope.ServiceProvider.GetRequiredService<LawReader>();
            var page = scope.ServiceProvider.GetRequiredService<LawReader>();
            var child = scope.ServiceProvider.GetRequiredService<LawReader>();
            await Task.WhenAll(
                layout.GetLastUpdateAsync(CancellationToken.None),
                page.GetHomeLawsAsync(["bgb", "stgb"], CancellationToken.None),
                child.GetLawAsync("bgb", CancellationToken.None));
        }
    }
}
