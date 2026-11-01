using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GesetzPortal.Tests.Persistence;

/// <summary>Проверки модели EF без подключения к базе.</summary>
public class ModelTests
{
    private static GesetzPortalDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<GesetzPortalDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only", npgsql => npgsql.UseVector())
            .Options);

    [Fact]
    public void Enum_columns_have_no_database_default()
    {
        // С DEFAULT в базе EF не передаёт значение, равное значению по умолчанию у перечисления
        // (Section = 0), и при запуске пишет предупреждение про sentinel.
        using var db = CreateContext();
        var offenders = db.Model.GetEntityTypes()
            .SelectMany(t => t.GetProperties())
            .Where(p => p.ClrType.IsEnum
                && (p.GetDefaultValueSql() is not null || p.FindAnnotation(RelationalAnnotationNames.DefaultValue) is not null))
            .Select(p => $"{p.DeclaringType.ClrType.Name}.{p.Name}")
            .ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void Cross_reference_kind_is_stored_as_text()
    {
        using var db = CreateContext();
        var property = db.Model.FindEntityType(typeof(CrossReference))!.FindProperty(nameof(CrossReference.TargetKind))!;
        Assert.Equal(typeof(string), property.GetProviderClrType());
    }
}
