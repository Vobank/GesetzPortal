using System.Reflection;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace GesetzPortal.Tests.Persistence;

/// <summary>
/// На сервере нет .NET SDK: миграции применяются SQL-скриптом (<c>dotnet ef migrations script --idempotent</c> → psql).
/// В таком скрипте каждая команда завёрнута в <c>DO … IF … END IF</c>, и команда без «;» в конце ломает весь скрипт
/// (репетиция переезда, ночь 06.11.2026, D48). Проверяем все миграции: SQL, написанный вручную, кончается «;».
/// </summary>
public class MigrationSqlTests
{
    public static TheoryData<string> Migrations()
    {
        var data = new TheoryData<string>();
        foreach (var t in typeof(GesetzPortalDbContext).Assembly.GetTypes()
                     .Where(t => t.IsSubclassOf(typeof(Migration)) && !t.IsAbstract).OrderBy(t => t.Name))
            data.Add(t.FullName!);
        return data;
    }

    [Theory]
    [MemberData(nameof(Migrations))]
    public void Raw_sql_in_up_ends_with_semicolon(string typeName)
    {
        var type = typeof(GesetzPortalDbContext).Assembly.GetType(typeName)!;
        var migration = (Migration)Activator.CreateInstance(type)!;
        var builder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");
        type.GetMethod("Up", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(migration, [builder]);
        foreach (var op in builder.Operations.OfType<SqlOperation>())
            Assert.True(op.Sql.TrimEnd().EndsWith(';'), $"{type.Name}: SQL без «;» в конце:\n{op.Sql.Trim()[..Math.Min(200, op.Sql.Trim().Length)]}");
    }

    [Fact]
    public void All_migrations_are_found() => Assert.True(Migrations().Count >= 18);
}
