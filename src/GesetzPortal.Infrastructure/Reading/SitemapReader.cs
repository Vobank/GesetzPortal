using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>
/// Адреса для sitemap (D33): все законы и действующие (не отменённые) нормы — тем же «сегментом», что у страниц
/// (номер, а если номер в законе не уникален — doknr, как в <see cref="LawReader"/>).
/// </summary>
public sealed class SitemapReader(GesetzPortalDbContext db)
{
    public sealed record Entry(string LawSlug, string? Segment);

    public async Task<IReadOnlyList<Entry>> GetAsync(CancellationToken ct)
    {
        var laws = await db.Laws.AsNoTracking().OrderBy(l => l.Slug).Select(l => new { l.Id, l.Slug }).ToListAsync(ct);
        var norms = await db.Norms.AsNoTracking()
            .Where(n => n.Versions.Any(v => v.ValidTo == null))
            .Select(n => new { n.LawId, n.Number, n.SourceId, n.Order, Repealed = n.Versions.Any(v => v.ValidTo == null && v.IsRepealed) })
            .ToListAsync(ct);
        var result = new List<Entry>(laws.Count + norms.Count);
        var byLaw = norms.GroupBy(n => n.LawId).ToDictionary(g => g.Key, g => g.OrderBy(n => n.Order).ToList());
        foreach (var law in laws)
        {
            result.Add(new Entry(law.Slug, null));
            if (!byLaw.TryGetValue(law.Id, out var list)) continue;
            var duplicates = list.Where(n => n.Number is not null).GroupBy(n => n.Number!).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
            foreach (var n in list.Where(n => !n.Repealed))
                result.Add(new Entry(law.Slug, n.Number is not null && !duplicates.Contains(n.Number) ? n.Number : n.SourceId));
        }
        return result;
    }
}
