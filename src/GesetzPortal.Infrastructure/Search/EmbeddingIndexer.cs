using System.Diagnostics;
using System.Linq.Expressions;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pgvector;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>
/// Считает векторы для абзацев действующих редакций законов ядра (<see cref="Law.IsConsultationEnabled"/>)
/// или всех законов (<see cref="EmbeddingOptions.AllLaws"/>), у которых вектора ещё нет.
/// Векторы другой модели и закрытых редакций удаляются. Повторный запуск продолжает с того места, где остановился.
/// </summary>
public sealed class EmbeddingIndexer(
    GesetzPortalDbContext db,
    IEmbeddingClient embeddings,
    EmbeddingOptions options,
    TimeProvider time,
    ILogger<EmbeddingIndexer> logger)
{
    public async Task<int> IndexAsync(CancellationToken ct)
    {
        var removed = await db.SubsectionEmbeddings
            .Where(e => e.Model != embeddings.Model || e.Subsection.NormVersion.ValidTo != null)
            .ExecuteDeleteAsync(ct);
        if (removed > 0) logger.LogInformation("Удалено устаревших векторов: {Count}", removed);

        var pending = Pending();
        var total = await pending.CountAsync(ct);
        if (total == 0) return 0;

        logger.LogInformation("Расчёт векторов ({Model}): абзацев {Total}", embeddings.Model, total);
        var stopwatch = Stopwatch.StartNew();
        var done = 0;
        // Порции идут по возрастанию Id: следующая начинается после последнего обработанного абзаца,
        // иначе база каждый раз заново просматривает все уже посчитанные (сотни тысяч при AllLaws)
        var lastId = 0L;

        while (true)
        {
            var batch = await Pending()
                .Where(s => s.Id > lastId)
                .OrderBy(s => s.Id)
                .Take(options.BatchSize)
                .Select(s => new
                {
                    s.Id,
                    s.Text,
                    s.NormVersion.Norm.Designation,
                    s.NormVersion.Norm.Title,
                    s.NormVersion.Norm.Law.Abbreviation,
                    s.NormVersion.Norm.Law.OfficialAbbreviation,
                })
                .ToListAsync(ct);
            if (batch.Count == 0) break;
            lastId = batch[^1].Id;

            var texts = batch
                .Select(b => TextFor(LawNames.DisplayAbbreviation(b.OfficialAbbreviation, b.Abbreviation), b.Designation, b.Title, b.Text, options.MaxChars))
                .ToList();
            var vectors = await embeddings.EmbedAsync(texts, ct);

            var now = time.GetUtcNow();
            for (var i = 0; i < batch.Count; i++)
            {
                db.SubsectionEmbeddings.Add(new SubsectionEmbedding
                {
                    SubsectionId = batch[i].Id,
                    Model = embeddings.Model,
                    Embedding = new Vector(vectors[i]),
                    CreatedAt = now,
                });
            }
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();

            done += batch.Count;
            if (done % (options.BatchSize * 50) < options.BatchSize || done == total)
                logger.LogInformation("Векторы: {Done} из {Total} ({Minutes:F1} мин)", done, total, stopwatch.Elapsed.TotalMinutes);
        }

        return done;
    }

    /// <summary>
    /// Текст для вектора: ссылка и заголовок нормы помогают модели понять, о чём абзац
    /// ("§ 573 BGB – Ordentliche Kündigung des Vermieters"), затем сам текст (обрезанный).
    /// </summary>
    public static string TextFor(string lawAbbreviation, string designation, string? normTitle, string text, int maxChars)
    {
        var head = normTitle is null ? $"{designation} {lawAbbreviation}" : $"{designation} {lawAbbreviation} – {normTitle}";
        var body = text.Length <= maxChars ? text : text[..maxChars];
        return $"{head}\n{body}";
    }

    private IQueryable<Subsection> Pending() =>
        db.Subsections
            .Where(InScope(options.AllLaws))
            .Where(s => !db.SubsectionEmbeddings.Any(e => e.SubsectionId == s.Id));

    /// <summary>Какие абзацы нуждаются в векторе: действующая редакция; закон ядра, если не <paramref name="allLaws"/>.</summary>
    public static Expression<Func<Subsection, bool>> InScope(bool allLaws) => allLaws
        ? s => s.NormVersion.ValidTo == null
        : s => s.NormVersion.ValidTo == null && s.NormVersion.Norm.Law.IsConsultationEnabled;
}
