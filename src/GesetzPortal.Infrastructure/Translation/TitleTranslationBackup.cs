using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GesetzPortal.Core.Translation;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Translation;

/// <summary>Строка резервной копии перевода заголовка (D41): всё, что нужно, чтобы восстановить запись без нового перевода.</summary>
public sealed record TitleTranslationRow(
    string LanguageCode, string LawSlug, string SourceHash, string SourceText, string Text, string Model,
    DateTimeOffset CreatedAt, bool IsReviewed);

/// <summary>
/// Резервная копия переводов заголовков в репозитории (решение D41, 05.11.2026): переводы сделаны платным API и есть только
/// в базе. Выгрузка — сжатый JSON Lines, по одной записи на строку, отсортировано (повторная выгрузка без изменений даёт тот
/// же файл). Загрузка только добавляет недостающие записи (ключ — язык, закон, хеш текста), ничего не меняет и не удаляет;
/// полная замена (для обновления сервера) — <see cref="ReplaceAllAsync"/>, одной транзакцией.
/// </summary>
public sealed class TitleTranslationBackup(GesetzPortalDbContext db)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<int> ExportAsync(string path, CancellationToken ct)
    {
        var rows = await db.TitleTranslations.AsNoTracking()
            .Select(t => new TitleTranslationRow(t.LanguageCode, t.LawSlug, t.SourceHash, t.SourceText, t.Text, t.Model, t.CreatedAt, t.IsReviewed))
            .ToListAsync(ct);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        await using var file = File.Create(path);
        await using var gzip = new GZipStream(file, CompressionLevel.SmallestSize);
        await using var writer = new StreamWriter(gzip, new UTF8Encoding(false));
        foreach (var line in Format(rows)) await writer.WriteLineAsync(line);
        return rows.Count;
    }

    public async Task<int> ImportAsync(string path, CancellationToken ct)
    {
        var rows = Parse(await ReadLinesAsync(path, ct));
        var existing = (await db.TitleTranslations.AsNoTracking()
                .Select(t => new { t.LanguageCode, t.LawSlug, t.SourceHash }).ToListAsync(ct))
            .Select(t => (t.LanguageCode, t.LawSlug, t.SourceHash)).ToHashSet();
        var missing = Missing(rows, existing);
        foreach (var chunk in missing.Chunk(2000))
        {
            db.TitleTranslations.AddRange(chunk.Select(r => new TitleTranslation
            {
                LanguageCode = r.LanguageCode, LawSlug = r.LawSlug, SourceHash = r.SourceHash, SourceText = r.SourceText,
                Text = r.Text, Model = r.Model, CreatedAt = r.CreatedAt, IsReviewed = r.IsReviewed,
            }));
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }
        return missing.Count;
    }

    /// <summary>
    /// Заменить ВСЕ переводы в базе переводами из файла (обновление сервера, задание владельца 06.11.2026): «всё или ничего».
    /// Сначала файл читается и проверяется целиком (до базы), потом в ОДНОЙ транзакции: удалить старые строки, записать
    /// новые, сверить число строк, подтвердить. Любая ошибка (файл испорчен, база отказала посреди записи, число не
    /// сошлось) — транзакция откатывается, в базе остаются прежние переводы. Раньше на репетиции было «очистить → загрузить»
    /// двумя командами: если загрузка падала, на сервере оставалась пустая таблица (D48).
    /// </summary>
    /// <returns>Сколько строк было и сколько стало.</returns>
    public async Task<(int Before, int After)> ReplaceAllAsync(string path, CancellationToken ct)
    {
        var rows = Parse(await ReadLinesAsync(path, ct));
        Validate(rows);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var before = await db.TitleTranslations.CountAsync(ct);
        await db.TitleTranslations.ExecuteDeleteAsync(ct);
        foreach (var chunk in rows.Chunk(2000))
        {
            db.TitleTranslations.AddRange(chunk.Select(r => new TitleTranslation
            {
                LanguageCode = r.LanguageCode, LawSlug = r.LawSlug, SourceHash = r.SourceHash, SourceText = r.SourceText,
                Text = r.Text, Model = r.Model, CreatedAt = r.CreatedAt, IsReviewed = r.IsReviewed,
            }));
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }
        var after = await db.TitleTranslations.CountAsync(ct);
        if (after != rows.Count)
            throw new InvalidOperationException($"После записи в базе {after} переводов, в файле {rows.Count} — замена отменена.");
        await tx.CommitAsync(ct);
        return (before, after);
    }

    /// <summary>Проверка файла до базы: не пустой, у каждой строки есть язык, хеш и перевод, ключи не повторяются.</summary>
    public static void Validate(IReadOnlyList<TitleTranslationRow> rows)
    {
        if (rows.Count == 0) throw new InvalidOperationException("Файл переводов пуст — замена отменена.");
        var bad = rows.FirstOrDefault(r => string.IsNullOrWhiteSpace(r.LanguageCode) || string.IsNullOrWhiteSpace(r.SourceHash)
                                           || string.IsNullOrWhiteSpace(r.Text) || r.LawSlug is null);
        if (bad is not null) throw new InvalidOperationException($"В файле переводов неполная строка ({bad.LanguageCode} {bad.LawSlug} {bad.SourceHash}) — замена отменена.");
        var keys = rows.Select(r => (r.LanguageCode, r.LawSlug, r.SourceHash)).ToList();
        if (keys.Distinct().Count() != keys.Count) throw new InvalidOperationException("В файле переводов повторяются ключи — замена отменена.");
    }

    /// <summary>Строки файла в постоянном порядке: язык, закон, хеш.</summary>
    public static IEnumerable<string> Format(IEnumerable<TitleTranslationRow> rows) =>
        rows.OrderBy(r => r.LanguageCode, StringComparer.Ordinal)
            .ThenBy(r => r.LawSlug, StringComparer.Ordinal)
            .ThenBy(r => r.SourceHash, StringComparer.Ordinal)
            .Select(r => JsonSerializer.Serialize(r, Json));

    public static IReadOnlyList<TitleTranslationRow> Parse(IEnumerable<string> lines) =>
        [.. lines.Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<TitleTranslationRow>(l, Json)!)];

    /// <summary>Записи файла, которых нет в базе (существующие не трогаются).</summary>
    public static IReadOnlyList<TitleTranslationRow> Missing(IEnumerable<TitleTranslationRow> rows,
        ISet<(string LanguageCode, string LawSlug, string SourceHash)> existing) =>
        [.. rows.Where(r => !existing.Contains((r.LanguageCode, r.LawSlug, r.SourceHash)))
            .DistinctBy(r => (r.LanguageCode, r.LawSlug, r.SourceHash))];

    private static async Task<List<string>> ReadLinesAsync(string path, CancellationToken ct)
    {
        await using var file = File.OpenRead(path);
        await using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        var lines = new List<string>();
        while (await reader.ReadLineAsync(ct) is { } line) lines.Add(line);
        return lines;
    }
}
