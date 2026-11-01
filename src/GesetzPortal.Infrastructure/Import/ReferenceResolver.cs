using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GesetzPortal.Infrastructure.Import;

/// <summary>
/// Связывает ссылки между нормами с конкретными нормами в базе.
/// Правила:
/// <list type="bullet">
/// <item>внешние ссылки (акты ЕС) не связываются никогда;</item>
/// <item>закон ищется по сокращению или полному названию; если закона нет в базе, ссылка ждёт —
///   она никогда не «проваливается» в тот же закон;</item>
/// <item>"Artikel N" ищется только среди статей, "§ N" — только среди параграфов;</item>
/// <item>книга SGB без слова "Sozialgesetzbuch" ("§ 47 des Dritten Buches") понятна только
///   внутри SGB: из SGB II это SGB III; из других законов такая ссылка не связывается.</item>
/// </list>
/// Запускается после импорта каждого закона и в конце всего прогона.
/// </summary>
public sealed class ReferenceResolver(GesetzPortalDbContext db, ILogger<ReferenceResolver> logger)
{
    private const int BatchSize = 5000;

    /// <summary>Слишком общие названия, по которым закон однозначно не определить.</summary>
    private static readonly HashSet<string> GenericNameKeys = ["gesetz", "verordnung", "ordnung", "abkomm", "übereinkomm", "vertrag", "konvention"];

    /// <param name="sourceLawId">Только ссылки из этого закона; null — все нераспознанные.</param>
    public async Task<int> ResolveAsync(int? sourceLawId, CancellationToken ct)
    {
        var (byAbbreviation, byName, sgbLaws) = await LoadLawIndexAsync(ct);
        var normsByLaw = new Dictionary<int, Dictionary<(NormKind, string), int>>();
        var resolved = 0;
        long lastId = 0;

        while (true)
        {
            var query = db.CrossReferences.Where(r => r.TargetNormId == null && !r.IsExternal && r.Id > lastId);
            if (sourceLawId is { } id)
                query = query.Where(r => r.SourceSubsection.NormVersion.Norm.LawId == id);

            var batch = await query
                .OrderBy(r => r.Id)
                .Take(BatchSize)
                .Select(r => new
                {
                    r.Id,
                    r.TargetKind,
                    r.TargetLawAbbreviation,
                    r.TargetLawName,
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
                if (r.TargetLawAbbreviation is { } abbreviation)
                {
                    if (!byAbbreviation.TryGetValue(ReferenceExtractor.NormalizeAbbreviation(abbreviation), out targetLawId))
                        continue; // закона нет в базе (или это не закон) — оставляем на потом
                }
                else if (r.TargetLawName is { } name)
                {
                    if (ReferenceExtractor.SgbBookNumber(name) is { } book)
                    {
                        if (!sgbLaws.Contains(r.SourceLawId) || !byAbbreviation.TryGetValue($"SGB{book}", out targetLawId))
                            continue;
                    }
                    else if (!byName.TryGetValue(ReferenceExtractor.LawNameKey(name), out targetLawId))
                        continue;
                }
                else
                {
                    targetLawId = r.SourceLawId;
                }

                if (!normsByLaw.TryGetValue(targetLawId, out var norms))
                {
                    norms = await LoadNormNumbersAsync(targetLawId, ct);
                    normsByLaw[targetLawId] = norms;
                }

                var kind = r.TargetKind == NormKind.Article ? NormKind.Article : NormKind.Section;
                if (norms.TryGetValue((kind, r.TargetNormNumber), out var normId))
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

    private async Task<(Dictionary<string, int> ByAbbreviation, Dictionary<string, int> ByName, HashSet<int> SgbLaws)> LoadLawIndexAsync(CancellationToken ct)
    {
        var laws = await db.Laws
            .OrderBy(l => l.Id)
            .Select(l => new { l.Id, l.Abbreviation, l.OfficialAbbreviation, l.Title, l.ShortTitle })
            .ToListAsync(ct);

        var byAbbreviation = new Dictionary<string, int>();
        var byName = new Dictionary<string, int>();
        var ambiguous = new HashSet<string>();
        var sgbLaws = new HashSet<int>();

        foreach (var l in laws)
        {
            var abbreviation = ReferenceExtractor.NormalizeAbbreviation(l.Abbreviation);
            byAbbreviation.TryAdd(abbreviation, l.Id);
            if (abbreviation.Length > 3 && abbreviation.StartsWith("SGB", StringComparison.Ordinal) && char.IsDigit(abbreviation[3]))
                sgbLaws.Add(l.Id);
            if (l.OfficialAbbreviation is { } official)
                byAbbreviation.TryAdd(ReferenceExtractor.NormalizeAbbreviation(official), l.Id);

            foreach (var key in NameKeys(l.Title, l.ShortTitle))
            {
                if (GenericNameKeys.Contains(key) || ambiguous.Contains(key)) continue;
                if (byName.TryGetValue(key, out var other) && other != l.Id)
                {
                    // Одно название у двух законов — не угадываем
                    byName.Remove(key);
                    ambiguous.Add(key);
                    continue;
                }
                byName[key] = l.Id;
            }
        }

        return (byAbbreviation, byName, sgbLaws);
    }

    /// <summary>
    /// Ключи для поиска по названию: полное и краткое название, а также их начало до
    /// "für/über/zur/zum/(", потому что в тексте пишут "des Grundgesetzes", а не полное
    /// "Grundgesetz für die Bundesrepublik Deutschland".
    /// </summary>
    private static IEnumerable<string> NameKeys(string title, string? shortTitle)
    {
        foreach (var name in new[] { title, shortTitle })
        {
            if (string.IsNullOrWhiteSpace(name)) continue;
            yield return ReferenceExtractor.LawNameKey(name);

            var head = name;
            foreach (var stop in new[] { "(", " - ", " – " })
            {
                var cut = head.IndexOf(stop, StringComparison.Ordinal);
                if (cut > 0) head = head[..cut];
            }
            foreach (var separator in new[] { " für ", " über ", " zur ", " zum ", " vom " })
            {
                var i = head.IndexOf(separator, StringComparison.OrdinalIgnoreCase);
                if (i > 0) head = head[..i];
            }
            yield return ReferenceExtractor.LawNameKey(head);
        }
    }

    private async Task<Dictionary<(NormKind, string), int>> LoadNormNumbersAsync(int lawId, CancellationToken ct)
    {
        var norms = await db.Norms
            .Where(n => n.LawId == lawId && n.Number != null
                && (n.Kind == NormKind.Section || n.Kind == NormKind.Article))
            .OrderBy(n => n.Order)
            .Select(n => new { n.Id, n.Kind, n.Number })
            .ToListAsync(ct);

        var map = new Dictionary<(NormKind, string), int>();
        foreach (var n in norms) map.TryAdd((n.Kind, n.Number!), n.Id);
        return map;
    }
}
