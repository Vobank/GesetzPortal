using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Import;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Reading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pgvector.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Подключает базу данных. Вызывается из Web и из Importer одинаково.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Не задана строка подключения 'ConnectionStrings:Default'. Проверьте appsettings.Development.json.");

        services.AddDbContext<GesetzPortalDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.UseVector();
                npgsql.MigrationsAssembly(typeof(GesetzPortalDbContext).Assembly.FullName);
            }));

        services.TryAddSingleton(TimeProvider.System);
        return services;
    }

    /// <summary>Чтение законов для сайта.</summary>
    public static IServiceCollection AddLawReading(this IServiceCollection services)
    {
        services.AddScoped<LawReader>();
        return services;
    }

    /// <summary>Импорт законов с gesetze-im-internet.de.</summary>
    public static IServiceCollection AddLawImport(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(_ => new GiiClient(GiiClient.CreateHttpClient()));
        services.AddScoped<LawImporter>();
        services.AddScoped<ReferenceResolver>();
        return services;
    }
}
