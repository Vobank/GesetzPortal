using System.Globalization;
using System.Net;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Reading;

/// <summary>
/// Чтение законов для сайта: список, оглавление, норма. Только действующие редакции.
/// Все запросы без отслеживания изменений (AsNoTracking) — страницы ничего не меняют.
/// </summary>
public sealed class LawReader(GesetzPortalDbContext db)
{
    /// <summary>Сколько ссылающихся норм показывать на странице нормы.</summary>
    public const int IncomingLimit = 100;

    private static readonly StringComparer GermanOrder = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), true);

    public async Task<IReadOnlyList<LawListItem>> GetLawsAsync(CancellationToken ct)
    {
        var laws = await db.Laws.AsNoTracking()
            .Select(l => new LawListItem(l.Slug, LawNames.DisplayAbbreviation(l.OfficialAbbreviation, l.Abbreviation),
                LawNames.DisplayTitle(l.Title), l.ShortTitle, l.Area))
            .ToListAsync(ct);
        return laws.OrderBy(l => l.Abbreviation, GermanOrder).ToList();
    }

    public Task<LawHeader?> GetLawAsync(string slug, CancellationToken ct) =>
        db.Laws.AsNoTracking()
            .Where(l => l.Slug == slug)
            .Select(l => new LawHeader(l.Id, l.Slug, LawNames.DisplayAbbreviation(l.OfficialAbbreviation, l.Abbreviation),
                LawNames.DisplayTitle(l.Title), l.ShortTitle,
                l.Area, l.EnactedOn, l.PublicationReference, l.StatusNote, l.LastCheckedAt ?? l.LastImportedAt))
            .SingleOrDefaultAsync(ct);

    /// <summary>Оглавление закона: разделы и нормы в порядке закона. null — закона нет.</summary>
    public async Task<LawOutline?> GetOutlineAsync(string slug, CancellationToken ct)
    {
        var law = await GetLawAsync(slug, ct);
        if (law is null) return null;

        var nodes = await db.StructureNodes.AsNoTracking()
            .Where(n => n.LawId == law.Id)
            .Select(n => new { n.Id, n.ParentId, n.Designation, n.Title, n.Order })
            .ToListAsync(ct);

        var norms = await CurrentNorms(law.Id)
            .Select(n => new
            {
                n.StructureNodeId, n.Designation, n.Title, n.Order, n.Number, n.SourceId,
                IsRepealed = n.Versions.Where(v => v.ValidTo == null).Select(v => v.IsRepealed).FirstOrDefault(),
            })
            .ToListAsync(ct);

        var duplicateNumbers = DuplicateNumbers(norms.Select(n => n.Number));

        // Строки оглавления по родителю (null — верхний уровень), в порядке закона
        var byParent = new Dictionary<int, List<(int Order, Func<OutlineItem> Build)>>();
        var top = new List<(int Order, Func<OutlineItem> Build)>();
        List<(int Order, Func<OutlineItem> Build)> ListFor(int? parentId)
        {
            if (parentId is not { } id) return top;
            if (!byParent.TryGetValue(id, out var list)) byParent[id] = list = [];
            return list;
        }

        var nodeIds = nodes.Select(n => n.Id).ToHashSet();
        foreach (var n in nodes)
        {
            var node = n;
            var parent = node.ParentId is { } p && nodeIds.Contains(p) ? p : (int?)null;
            ListFor(parent).Add((node.Order, () => new OutlineItem(node.Designation, node.Title, null, false, Build(ListFor(node.Id)))));
        }
        foreach (var n in norms)
        {
            var norm = n;
            var parent = norm.StructureNodeId is { } p && nodeIds.Contains(p) ? p : (int?)null;
            var segment = SegmentFor(norm.Number, norm.SourceId, duplicateNumbers);
            ListFor(parent).Add((norm.Order, () => new OutlineItem(norm.Designation, norm.Title, segment, norm.IsRepealed, [])));
        }

        static IReadOnlyList<OutlineItem> Build(List<(int Order, Func<OutlineItem> Build)> list) =>
            list.OrderBy(x => x.Order).Select(x => x.Build()).ToList();

        return new LawOutline(law, Build(top), norms.Count);
    }

    /// <summary>Норма с абзацами, ссылками и соседями. null — закона или нормы нет.</summary>
    public async Task<NormPage?> GetNormAsync(string slug, string segment, CancellationToken ct)
    {
        var law = await GetLawAsync(slug, ct);
        if (law is null) return null;

        var candidates = await CurrentNorms(law.Id)
            .Where(n => n.SourceId == segment || n.Number == segment)
            .Select(n => new { n.Id, n.SourceId, n.Number, n.Designation, n.Title, n.Kind, n.Order, n.StructureNodeId })
            .ToListAsync(ct);

        // doknr точнее номера; среди одинаковых номеров — параграф или статья, потом первая по порядку
        var norm = candidates.FirstOrDefault(c => c.SourceId == segment)
            ?? candidates
                .OrderBy(c => c.Kind is NormKind.Section or NormKind.Article ? 0 : 1)
                .ThenBy(c => c.Order)
                .FirstOrDefault();
        if (norm is null) return null;

        var sameNumberCount = norm.Number is null ? 0 : await CurrentNorms(law.Id).CountAsync(n => n.Number == norm.Number, ct);
        var ownSegment = norm.Number is not null && sameNumberCount == 1 ? norm.Number : norm.SourceId;

        var version = await db.NormVersions.AsNoTracking()
            .Where(v => v.NormId == norm.Id && v.ValidTo == null)
            .Select(v => new { v.Id, v.IsRepealed })
            .SingleAsync(ct);

        var subsections = await db.Subsections.AsNoTracking()
            .Where(s => s.NormVersionId == version.Id)
            .OrderBy(s => s.Order)
            .Select(s => new { s.Id, s.Number, s.Html, s.Text })
            .ToListAsync(ct);

        var links = await db.CrossReferences.AsNoTracking()
            // Нормы из развёрнутых диапазонов в тексте не подсвечиваются: их номеров там нет
            .Where(r => r.SourceSubsection.NormVersionId == version.Id && r.TargetNormId != null && !r.IsRangeMember)
            .OrderBy(r => r.Id)
            .Select(r => new
            {
                r.SourceSubsectionId,
                r.RawText,
                r.TargetNormNumber,
                r.TargetSubsectionNumber,
                TargetLawSlug = r.TargetNorm!.Law.Slug,
                TargetNumber = r.TargetNorm.Number,
                TargetSourceId = r.TargetNorm.SourceId,
            })
            .ToListAsync(ct);

        var linksBySubsection = links
            .GroupBy(l => l.SourceSubsectionId)
            .ToDictionary(g => g.Key, g => g
                .Select(l => new OutgoingLink(l.RawText, l.TargetNormNumber, l.TargetLawSlug,
                    l.TargetNumber ?? l.TargetSourceId, l.TargetSubsectionNumber))
                .ToList());

        var views = subsections
            .Select(s => new SubsectionView(
                s.Number,
                s.Html ?? $"<p>{WebUtility.HtmlEncode(s.Text)}</p>",
                s.Text,
                linksBySubsection.GetValueOrDefault(s.Id) ?? []))
            .ToList();

        var (incoming, incomingTotal) = await IncomingAsync(norm.Id, law.Id, ct);

        return new NormPage(
            law,
            norm.Designation,
            norm.Title,
            norm.Kind,
            ownSegment,
            version.IsRepealed,
            await BreadcrumbAsync(law.Id, norm.StructureNodeId, ct),
            await NeighbourAsync(law.Id, norm.Order, previous: true, ct),
            await NeighbourAsync(law.Id, norm.Order, previous: false, ct),
            views,
            incoming,
            incomingTotal);
    }

    // ---------- Части страницы нормы ----------

    private async Task<IReadOnlyList<Crumb>> BreadcrumbAsync(int lawId, int? nodeId, CancellationToken ct)
    {
        if (nodeId is null) return [];

        var nodes = await db.StructureNodes.AsNoTracking()
            .Where(n => n.LawId == lawId)
            .Select(n => new { n.Id, n.ParentId, n.Designation, n.Title })
            .ToDictionaryAsync(n => n.Id, ct);

        var chain = new List<Crumb>();
        var guard = 0;
        for (var id = nodeId; id is { } current && nodes.TryGetValue(current, out var node) && guard++ < 20; id = node.ParentId)
            chain.Add(new Crumb(node.Designation, node.Title));
        chain.Reverse();
        return chain;
    }

    private async Task<NormLink?> NeighbourAsync(int lawId, int order, bool previous, CancellationToken ct)
    {
        var query = CurrentNorms(lawId);
        query = previous
            ? query.Where(n => n.Order < order).OrderByDescending(n => n.Order)
            : query.Where(n => n.Order > order).OrderBy(n => n.Order);

        var n = await query.Select(n => new { n.Designation, n.Title, n.Number, n.SourceId }).FirstOrDefaultAsync(ct);
        if (n is null) return null;

        var unique = n.Number is not null && await CurrentNorms(lawId).CountAsync(x => x.Number == n.Number, ct) == 1;
        return new NormLink(n.Designation, n.Title, unique ? n.Number! : n.SourceId);
    }

    /// <summary>Нормы (из действующих редакций), которые ссылаются на эту: сначала свой закон.</summary>
    private async Task<(IReadOnlyList<IncomingReference> Items, int Total)> IncomingAsync(int normId, int lawId, CancellationToken ct)
    {
        var rows = await db.CrossReferences.AsNoTracking()
            .Where(r => r.TargetNormId == normId && r.SourceSubsection.NormVersion.ValidTo == null)
            .Select(r => new
            {
                SourceNormId = r.SourceSubsection.NormVersion.NormId,
                SubsectionNumber = r.SourceSubsection.Number,
                LawId = r.SourceSubsection.NormVersion.Norm.LawId,
                r.SourceSubsection.NormVersion.Norm.Law.Slug,
                Abbreviation = LawNames.DisplayAbbreviation(
                    r.SourceSubsection.NormVersion.Norm.Law.OfficialAbbreviation, r.SourceSubsection.NormVersion.Norm.Law.Abbreviation),
                r.SourceSubsection.NormVersion.Norm.Designation,
                r.SourceSubsection.NormVersion.Norm.Title,
                r.SourceSubsection.NormVersion.Norm.Number,
                r.SourceSubsection.NormVersion.Norm.SourceId,
                r.SourceSubsection.NormVersion.Norm.Order,
            })
            .ToListAsync(ct);

        var grouped = rows
            .GroupBy(r => r.SourceNormId)
            .Select(g =>
            {
                var f = g.First();
                var subsections = g.Select(x => x.SubsectionNumber).OfType<string>().Distinct().ToList();
                return (f.LawId, f.Abbreviation, f.Order, Item: new IncomingReference(
                    f.Slug, f.Abbreviation, f.Designation, f.Title, f.Number ?? f.SourceId, subsections));
            })
            .OrderBy(x => x.LawId == lawId ? 0 : 1)
            .ThenBy(x => x.Abbreviation, GermanOrder)
            .ThenBy(x => x.Order)
            .Select(x => x.Item)
            .ToList();

        return (grouped.Take(IncomingLimit).ToList(), grouped.Count);
    }

    // ---------- Общее ----------

    /// <summary>Нормы закона, у которых есть действующая редакция.</summary>
    private IQueryable<Norm> CurrentNorms(int lawId) =>
        db.Norms.AsNoTracking().Where(n => n.LawId == lawId && n.Versions.Any(v => v.ValidTo == null));

    private static HashSet<string> DuplicateNumbers(IEnumerable<string?> numbers) =>
        numbers.OfType<string>().GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();

    private static string SegmentFor(string? number, string sourceId, HashSet<string> duplicates) =>
        number is not null && !duplicates.Contains(number) ? number : sourceId;
}
