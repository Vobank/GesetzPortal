using System.IO.Compression;
using System.Text;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Translation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GesetzPortal.Tests.Translation;

/// <summary>Проверки на настоящем PostgreSQL (временная база, удаляется после теста): нужна база из docker-compose.yml.</summary>
public sealed class DbFactAttribute : FactAttribute
{
    public DbFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_DB_TESTS") != "1")
            Skip = "Проверка на базе: нужен PostgreSQL из docker-compose.yml (GESETZPORTAL_DB_TESTS=1).";
    }
}

/// <summary>
/// Замена всех переводов заголовков «всё или ничего» (задание владельца 06.11.2026): при любой ошибке в базе остаются
/// прежние переводы — на репетиции обновления «очистить → загрузить» двумя командами могло оставить пустую таблицу (D48).
/// </summary>
public class TitleTranslationReplaceTests
{
    private static TitleTranslationRow Row(string hash, string text, string lang = "ru") =>
        new(lang, "bgb", hash, "Kündigung", text, "claude-haiku-5-5", new DateTimeOffset(2026, 11, 6, 10, 0, 0, TimeSpan.Zero), false);

    [Fact]
    public void Validate_rejects_empty_incomplete_and_duplicate_files()
    {
        Assert.Throws<InvalidOperationException>(() => TitleTranslationBackup.Validate([]));
        Assert.Throws<InvalidOperationException>(() => TitleTranslationBackup.Validate([Row("a", "Расторжение"), Row("b", " ")]));
        Assert.Throws<InvalidOperationException>(() => TitleTranslationBackup.Validate([Row("a", "Расторжение"), Row("a", "Другое")]));
        TitleTranslationBackup.Validate([Row("a", "Расторжение"), Row("b", "Найм")]);
    }

    [DbFact]
    public async Task Replace_is_all_or_nothing_on_a_real_database()
    {
        var server = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
        var name = "gesetzportal_test_" + Guid.NewGuid().ToString("N")[..12];
        var admin = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false }.ConnectionString;
        await Exec(admin, $"CREATE DATABASE {name}");
        var dir = Path.Combine(Path.GetTempPath(), name);
        Directory.CreateDirectory(dir);
        try
        {
            var options = new DbContextOptionsBuilder<GesetzPortalDbContext>()
                .UseNpgsql(new NpgsqlConnectionStringBuilder(server) { Database = name, Pooling = false }.ConnectionString, o => o.UseVector())
                .Options;
            await using (var db = new GesetzPortalDbContext(options)) await db.Database.EnsureCreatedAsync();

            // Было: 2 перевода
            await using (var db = new GesetzPortalDbContext(options))
                await new TitleTranslationBackup(db).ImportAsync(Write(dir, "old", [Row("a", "старый А"), Row("b", "старый Б")]), CancellationToken.None);

            // 1. Нормальная замена: стало 3
            await using (var db = new GesetzPortalDbContext(options))
                Assert.Equal((2, 3), await new TitleTranslationBackup(db).ReplaceAllAsync(
                    Write(dir, "good", [Row("a", "новый А"), Row("b", "новый Б"), Row("c", "новый В")]), CancellationToken.None));
            Assert.Equal(["новый А", "новый Б", "новый В"], await Texts(options));

            // 2. База отказывает посреди записи (код языка длиннее столбца, 10 знаков) — уже после удаления старых строк
            await using (var db = new GesetzPortalDbContext(options))
                await Assert.ThrowsAnyAsync<Exception>(() => new TitleTranslationBackup(db).ReplaceAllAsync(
                    Write(dir, "db-fails", [Row("a", "сломано"), Row("x", "слишком длинный код", lang: "ru-RU-x-langer")]), CancellationToken.None));
            Assert.Equal(["новый А", "новый Б", "новый В"], await Texts(options));

            // 3. Испорченный файл (обрезан на середине) — до базы дело не доходит
            var broken = Path.Combine(dir, "broken.jsonl.gz");
            var good = await File.ReadAllBytesAsync(Path.Combine(dir, "good.jsonl.gz"));
            await File.WriteAllBytesAsync(broken, good[..(good.Length / 2)]);
            await using (var db = new GesetzPortalDbContext(options))
                await Assert.ThrowsAnyAsync<Exception>(() => new TitleTranslationBackup(db).ReplaceAllAsync(broken, CancellationToken.None));
            Assert.Equal(["новый А", "новый Б", "новый В"], await Texts(options));
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await Exec(admin, $"DROP DATABASE IF EXISTS {name} WITH (FORCE)");
            Directory.Delete(dir, recursive: true);
        }
    }

    private static async Task<List<string>> Texts(DbContextOptions<GesetzPortalDbContext> options)
    {
        await using var db = new GesetzPortalDbContext(options);
        return await db.TitleTranslations.OrderBy(t => t.SourceHash).Select(t => t.Text).ToListAsync();
    }

    private static string Write(string dir, string name, IEnumerable<TitleTranslationRow> rows)
    {
        var path = Path.Combine(dir, name + ".jsonl.gz");
        using var file = File.Create(path);
        using var gzip = new GZipStream(file, CompressionLevel.Fastest);
        using var writer = new StreamWriter(gzip, new UTF8Encoding(false));
        foreach (var line in TitleTranslationBackup.Format(rows)) writer.WriteLine(line);
        return path;
    }

    private static async Task Exec(string connection, string sql)
    {
        await using var conn = new NpgsqlConnection(connection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }
}
