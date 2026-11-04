using System.Diagnostics;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Reading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pgvector;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>
/// Строит «паспорта» норм на языке перевода (<see cref="TranslatedNormTitle"/>, S14a) из переводов заголовков: для каждой
/// действующей нормы с заголовком и переводом — «закон › раздел › заголовок»; изменившиеся пересчитываются, лишние
/// удаляются, векторы считаются локально (bge-m3, Ollama). Бесплатно, без передачи данных: только тексты законов.
/// </summary>
public sealed class TranslatedTitleIndexer(GesetzPortalDbContext db, IEmbeddingClient embeddings, EmbeddingOptions options,
    TimeProvider time, ILogger<TranslatedTitleIndexer> logger)
{
    /// <summary>Строка паспорта: непустые части через « › ».</summary>
    public static string TextFor(string? law, string? section, string title) =>
        string.Join(" › ", new[] { CleanLawName(law), section, title }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));

    /// <summary>
    /// Название закона без служебных приписок: «Социальный кодекс … (статья 1 Закона от 27 декабря 2003 года, BGBl. I S.
    /// 3022)» → без скобок с датой и BGBl — они только размывают смысл паспорта (замер 04.11.2026).
    /// </summary>
    public static string? CleanLawName(string? law) =>
        law is null ? null : System.Text.RegularExpressions.Regex.Replace(law,
            @"\s*\((?=[^()]*(?:BGBl|Закон[а-я]* от|стать[а-я]* \d|Artikel \d|\d{4} года))[^()]*\)", "").Trim();

    public async Task<(int Changed, int Removed, int Embedded)> IndexAsync(string languageCode, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        // Переводы: «закон|хеш» → текст; "" — общий перевод
        var translations = (await db.TitleTranslations.AsNoTracking().Where(t => t.LanguageCode == languageCode)
                .Select(t => new { t.LawSlug, t.SourceHash, t.Text }).ToListAsync(ct))
            .GroupBy(t => t.LawSlug + "|" + t.SourceHash).ToDictionary(g => g.Key, g => g.First().Text);
        string? Translate(string lawSlug, string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var hash = TitleTranslations.Hash(text);
            return translations.GetValueOrDefault(lawSlug + "|" + hash) ?? translations.GetValueOrDefault("|" + hash);
        }

        var laws = await db.Laws.AsNoTracking().Select(l => new { l.Id, l.Slug, l.Title }).ToDictionaryAsync(l => l.Id, ct);
        var nodes = await db.StructureNodes.AsNoTracking().Select(n => new { n.Id, n.Title }).ToDictionaryAsync(n => n.Id, ct);
        var norms = await db.Norms.AsNoTracking()
            .Where(n => n.Versions.Any(v => v.ValidTo == null && !v.IsRepealed))
            .Select(n => new { n.Id, n.LawId, n.Title, n.Designation, n.StructureNodeId })
            .ToListAsync(ct);

        var wanted = new Dictionary<int, string>();
        foreach (var n in norms)
        {
            if (!laws.TryGetValue(n.LawId, out var law)) continue;
            var section = n.StructureNodeId is { } id && nodes.TryGetValue(id, out var node) ? Translate(law.Slug, node.Title) : null;
            // Норма без заголовка (StAG § 10 — в законе заголовков нет): закон › раздел › обозначение
            var title = Translate(law.Slug, n.Title) ?? (string.IsNullOrWhiteSpace(n.Title) && section is not null ? n.Designation : null);
            if (title is null) continue;
            wanted[n.Id] = TextFor(Translate("", law.Title), section, title);
        }

        var existing = await db.TranslatedNormTitles.Where(t => t.LanguageCode == languageCode)
            .Select(t => new { t.NormId, t.SourceHash }).ToDictionaryAsync(t => t.NormId, t => t.SourceHash, ct);

        var removedIds = existing.Keys.Where(id => !wanted.ContainsKey(id)).ToList();
        var removed = 0;
        foreach (var chunk in removedIds.Chunk(2000))
            removed += await db.TranslatedNormTitles.Where(t => t.LanguageCode == languageCode && chunk.Contains(t.NormId)).ExecuteDeleteAsync(ct);

        var now = time.GetUtcNow();
        var changed = 0;
        foreach (var chunk in wanted.Where(w => existing.GetValueOrDefault(w.Key) != TitleTranslations.Hash(w.Value)).Chunk(2000))
        {
            var ids = chunk.Select(c => c.Key).ToList();
            var rows = await db.TranslatedNormTitles.Where(t => t.LanguageCode == languageCode && ids.Contains(t.NormId))
                .ToDictionaryAsync(t => t.NormId, ct);
            foreach (var (normId, text) in chunk)
            {
                if (!rows.TryGetValue(normId, out var row))
                {
                    row = new TranslatedNormTitle { NormId = normId, LanguageCode = languageCode, Text = text, SourceHash = "" };
                    db.TranslatedNormTitles.Add(row);
                }
                row.Text = text;
                row.SourceHash = TitleTranslations.Hash(text);
                row.Model = null;
                row.Embedding = null;
                row.UpdatedAt = now;
                changed++;
            }
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }

        var embedded = options.Enabled ? await EmbedAsync(languageCode, ct) : 0;
        logger.LogInformation("Паспорта норм ({Lang}): всего {Total}, новых и изменённых {Changed}, удалено {Removed}, векторов {Embedded} ({Seconds:F0} с)",
            languageCode, wanted.Count, changed, removed, embedded, stopwatch.Elapsed.TotalSeconds);
        return (changed, removed, embedded);
    }

    private async Task<int> EmbedAsync(string languageCode, CancellationToken ct)
    {
        var done = 0;
        while (true)
        {
            var batch = await db.TranslatedNormTitles
                .Where(t => t.LanguageCode == languageCode && (t.Embedding == null || t.Model != embeddings.Model))
                .OrderBy(t => t.NormId).Take(options.BatchSize).ToListAsync(ct);
            if (batch.Count == 0) break;
            var vectors = await embeddings.EmbedAsync(batch.Select(b => b.Text).ToList(), ct);
            for (var i = 0; i < batch.Count; i++)
            {
                batch[i].Embedding = new Vector(vectors[i]);
                batch[i].Model = embeddings.Model;
            }
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            done += batch.Count;
            if (done % (options.BatchSize * 100) < options.BatchSize)
                logger.LogInformation("Векторы паспортов норм: {Done}", done);
        }
        return done;
    }
}
