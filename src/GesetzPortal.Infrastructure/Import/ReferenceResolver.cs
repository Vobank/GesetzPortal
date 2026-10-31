using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GesetzPortal.Infrastructure.Import;

/// <summary>
/// Связывает ссылки между нормами ("§ 242 BGB") с конкретными нормами в базе.
/// Запускается после импорта каждого закона и в конце всего прогона:
/// ссылка на закон, который ещё не импортирован, распознается при следующем проходе.
/// </summary>
public sealed class ReferenceResolver(GesetzPortalDbContext db, ILogger<ReferenceResolver> logger)
{
    private const int BatchSize = 5000;

    /// <param name="sourceLawId">Только ссылки из этого закона; null — все нераспознанные.</param>
    public async Task<int> ResolveAsync(int? sourceLawId, CancellationToken ct)
    {
        var lawByAbbreviation = await LoadLawAbbreviationsAsync(ct);
        var normsByLaw = new Dictionary<int, Dictionary<string, int>>();
        var resolved = 0;
        long lastId = 0;

        while (true)
        {
            var query = db.CrossReferences.Where(r => r.TargetNormId == null && r.Id > lastId);
            if (sourceLawId is { } id)
                query = query.Where(r => r.SourceSubsection.NormVersion.Norm.LawId == id);

            var batch = await query
                .OrderBy(r => r.Id)
                .Take(BatchSize)
                .Select(r => new
                {
                    r.Id,
                    r.TargetLawAbbreviation,
                    r.TargetNormNumber,
                    SourceLawId = r.SourceSubsection.NormVersion.Norm.LawId,
                })
                .ToListAsync(ct);

            if (batch.Count == 0) break;
            lastId = batch[^1].Id;

            var targets = new Dictionary<int, List<long>>(); // NormId → ссылки на неё
            foreach (var r in batch)
            {
                int targetLawId;
                if (r.TargetLawAbbreviation is null)
                    targetLawId = r.SourceLawId;
                else if (!lawByAbbreviation.TryGetValue(ReferenceExtractor.NormalizeAbbreviation(r.TargetLawAbbreviation), out targetLawId))
                    continue; // закона нет в базе (или это не закон) — оставляем на потом

                if (!normsByLaw.TryGetValue(targetLawId, out var norms))
                {
                    norms = await LoadNormNumbersAsync(targetLawId, ct);
                    normsByLaw[targetLawId] = norms;
                }

                if (norms.TryGetValue(r.TargetNormNumber, out var normId))
                {
                    if (!targets.TryGetValue(normId, out var list)) targets[normId] = list = [];
                    list.Add(r.Id);
                }
            }

            foreach (var (normId, ids) in targets)
            {
                resolved += await db.CrossReferences
                    .Where(r => ids.Contains(r.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.TargetNormId, normId), ct);
            }
        }

        if (resolved > 0)
            logger.LogInformation("Распознано ссылок между нормами: {Count}", resolved);
        return resolved;
    }

    private async Task<Dictionary<string, int>> LoadLawAbbreviationsAsync(CancellationToken ct)
    {
        var laws = await db.Laws
            .OrderBy(l => l.Id)
            .Select(l => new { l.Id, l.Abbreviation, l.OfficialAbbreviation })
            .ToListAsync(ct);

        var map = new Dictionary<string, int>();
        foreach (var l in laws)
        {
            map.TryAdd(ReferenceExtractor.NormalizeAbbreviation(l.Abbreviation), l.Id);
            if (l.OfficialAbbreviation is { } official)
                map.TryAdd(ReferenceExtractor.NormalizeAbbreviation(official), l.Id);
        }
        return map;
    }

    private async Task<Dictionary<string, int>> LoadNormNumbersAsync(int lawId, CancellationToken ct)
    {
        var norms = await db.Norms
            .Where(n => n.LawId == lawId && n.Number != null)
            .OrderBy(n => n.Order)
            .Select(n => new { n.Id, n.Number })
            .ToListAsync(ct);

        var map = new Dictionary<string, int>();
        foreach (var n in norms) map.TryAdd(n.Number!, n.Id);
        return map;
    }
}
