using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

        return services;
    }
}
