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

    private sealed record DirectoryRow(int Id, string Slug, string Abbreviation, string? OfficialAbbreviation, string Title,
        LawKind Kind, LegalArea Area, int CitingLawCount);

    private sealed class TitleMatch
    {
        public int Id { get; set; }
        public double Similarity { get; set; }
        public bool Contains { get; set; }
    }

    /// <summary>
    /// Список законов с поиском по названию, отраслью, видом акта, буквой и страницами (решение Q17).
    /// Все 6 143 закона читаются короткими строками (~10 мс), фильтры и счётчики — в памяти; похожесть названий — в базе (pg_trgm).
    /// </summary>
    public async Task<LawDirectoryPage> GetDirectoryAsync(LawDirectoryFilter filter, CancellationToken ct)
    {
        var all = await LoadDirectoryAsync(ct);

        // Найденное по запросу — по оценке; без запроса — по алфавиту сокращений, не буквы («§ 118a …», «1-DM-…») — в конце
        List<(DirectoryRow Row, LawDirectoryEntry Entry)> found;
        var query = filter.Query?.Trim() ?? "";
        if (query.Length > 0)
        {
            found = (await RankByNameAsync(all, query, ct)).Select(x => (x.Row, x.Entry)).ToList();
        }
        else
        {
            found = all
                .OrderBy(x => LawDirectory.LetterOf(x.Entry.Abbreviation) == LawDirectory.OtherLetter ? 1 : 0)
                .ThenBy(x => x.Entry.Abbreviation, GermanOrder)
                .ToList();
        }

        bool AreaOk((DirectoryRow Row, LawDirectoryEntry Entry) x) => filter.Area is null || x.Row.Area == filter.Area;
        bool KindOk((DirectoryRow Row, LawDirectoryEntry Entry) x) => filter.Kind is null || x.Row.Kind == filter.Kind;
        bool LetterOk((DirectoryRow Row, LawDirectoryEntry Entry) x) => filter.Letter is null || LawDirectory.LetterOf(x.Entry.Abbreviation) == filter.Letter;

        // Счётчик каждого фильтра — при остальных выбранных фильтрах, но без него самого
        var letters = found.Where(x => AreaOk(x) && KindOk(x))
            .GroupBy(x => LawDirectory.LetterOf(x.Entry.Abbreviation))
            .Select(g => (g.Key, g.Count()))
            .OrderBy(g => g.Key == LawDirectory.OtherLetter ? 1 : 0).ThenBy(g => g.Key)
            .ToList();
        var kinds = found.Where(x => AreaOk(x) && LetterOk(x)).GroupBy(x => x.Row.Kind).ToDictionary(g => g.Key, g => g.Count());
        var areas = found.Where(x => KindOk(x) && LetterOk(x)).GroupBy(x => x.Row.Area).ToDictionary(g => g.Key, g => g.Count());

        var selected = found.Where(x => AreaOk(x) && KindOk(x) && LetterOk(x)).ToList();
        var (page, pageCount) = LawDirectory.Paging(selected.Count, filter.Page);
        var laws = selected.Skip((page - 1) * LawDirectory.PageSize).Take(LawDirectory.PageSize).Select(x => x.Entry).ToList();

        var bySlug = all.ToDictionary(x => x.Row.Slug, x => x.Entry);
        var main = filter.IsEmpty
            ? Gii.LawCatalog.MainLaws.Select(s => bySlug.GetValueOrDefault(s)).OfType<LawDirectoryEntry>().ToList()
            : [];

        return new LawDirectoryPage(laws, selected.Count, page, pageCount, letters, kinds, areas, main);
    }

    /// <summary>
    /// Законы, чьё сокращение или название явно совпадает с запросом страницы поиска («BGB», «Mindestlohngesetz»,
    /// «Aufentaltsgesetz»): оценка не ниже <see cref="LawDirectory.StrongMatch"/>, до <paramref name="limit"/> штук.
    /// Длинный вопрос обычной речью (больше 4 слов) — не название закона, пусто.
    /// </summary>
    public async Task<(IReadOnlyList<LawDirectoryEntry> Laws, int Total)> FindLawsByNameAsync(string query, int limit, CancellationToken ct)
    {
        query = query.Trim();
        if (query.Length < 2 || query.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > 4) return ([], 0);
        var ranked = await RankByNameAsync(await LoadDirectoryAsync(ct), query, ct);
        var strong = ranked.Where(x => x.Score >= LawDirectory.StrongMatch).Select(x => x.Entry).Take(limit).ToList();
        return (strong, strong.Count == 0 ? 0 : ranked.Count);
    }

    private async Task<List<(DirectoryRow Row, LawDirectoryEntry Entry)>> LoadDirectoryAsync(CancellationToken ct)
    {
        var rows = await db.Laws.AsNoTracking()
            .Select(l => new DirectoryRow(l.Id, l.Slug, l.Abbreviation, l.OfficialAbbreviation, l.Title, l.Kind, l.Area, l.CitingLawCount))
            .ToListAsync(ct);
        return rows.Select(r => (Row: r, Entry: new LawDirectoryEntry(r.Slug, LawNames.DisplayAbbreviation(r.OfficialAbbreviation, r.Abbreviation),
            LawNames.DisplayTitle(r.Title), r.Kind, r.Area))).ToList();
    }

    /// <summary>Законы, подходящие под запрос по названию, по убыванию оценки (<see cref="LawDirectory.Score"/>).</summary>
    private async Task<List<(DirectoryRow Row, LawDirectoryEntry Entry, double Score)>> RankByNameAsync(
        List<(DirectoryRow Row, LawDirectoryEntry Entry)> all, string query, CancellationToken ct)
    {
        if (query.Length > 200) query = query[..200];
        var titles = await TitleMatchesAsync(query, ct);
        return all
            .Select(x => (x.Row, x.Entry, Score: LawDirectory.Score(
                LawDirectory.AbbreviationMatch(query, [x.Entry.Abbreviation, x.Row.Abbreviation, x.Row.OfficialAbbreviation]),
                titles.TryGetValue(x.Row.Id, out var t) ? (double?)t.Similarity : null,
                t?.Contains ?? false,
                x.Row.CitingLawCount)))
            .Where(x => x.Score is not null)
            .OrderByDescending(x => x.Score).ThenBy(x => x.Entry.Abbreviation, GermanOrder)
            .Select(x => (x.Row, x.Entry, x.Score!.Value))
            .ToList();
    }

    /// <summary>
    /// Законы, название или сокращения которых похожи на запрос (pg_trgm: опечатки, часть слова) или содержат его.
    /// Выражение — то же, что в индексе IX_Laws_NameTrgm, иначе индекс не используется. Запрос короче 3 знаков —
    /// только по сокращениям (в памяти): «GG», «AO».
    /// </summary>
    private async Task<Dictionary<int, TitleMatch>> TitleMatchesAsync(string query, CancellationToken ct)
    {
        var q = query.ToLowerInvariant();
        if (q.Length < 3) return [];
        var pattern = "%" + q.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
        var matches = await db.Database.SqlQuery<TitleMatch>($"""
            SELECT l."Id",
                   word_similarity({q}, lower(coalesce(l."OfficialAbbreviation", '') || ' ' || l."Abbreviation" || ' ' || coalesce(l."ShortTitle", '') || ' ' || l."Title"))::float8 AS "Similarity",
                   lower(coalesce(l."OfficialAbbreviation", '') || ' ' || l."Abbreviation" || ' ' || coalesce(l."ShortTitle", '') || ' ' || l."Title") LIKE {pattern} AS "Contains"
            FROM "Laws" l
            WHERE {q} <% lower(coalesce(l."OfficialAbbreviation", '') || ' ' || l."Abbreviation" || ' ' || coalesce(l."ShortTitle", '') || ' ' || l."Title")
               OR lower(coalesce(l."OfficialAbbreviation", '') || ' ' || l."Abbreviation" || ' ' || coalesce(l."ShortTitle", '') || ' ' || l."Title") LIKE {pattern}
            """).ToListAsync(ct);
        return matches.ToDictionary(m => m.Id);
    }

    /// <summary>
    /// Глоссарий (G1): термины, у которых есть переводы (термины словаря синонимов без переводов сюда не входят),
    /// по алфавиту; перевод — на язык страницы.
    /// </summary>
    public async Task<IReadOnlyList<GlossaryEntry>> GetGlossaryAsync(string languageCode, CancellationToken ct)
    {
        var rows = await db.LegalTerms.AsNoTracking()
            .Where(t => t.Translations.Any())
            .Select(t => new
            {
                t.Term, t.Slug, t.Definition,
                Translation = t.Translations.Where(x => x.LanguageCode == languageCode)
                    .Select(x => new { x.Translation, x.Explanation, x.IsReviewed }).FirstOrDefault(),
                Norm = t.PrimaryNorm == null ? null : new
                {
                    t.PrimaryNorm.Law.Slug, t.PrimaryNorm.Law.Abbreviation, t.PrimaryNorm.Law.OfficialAbbreviation,
                    t.PrimaryNorm.Designation, t.PrimaryNorm.Number, t.PrimaryNorm.SourceId,
                },
            })
            .ToListAsync(ct);
        return rows
            .Select(r => new GlossaryEntry(r.Term, r.Slug, r.Definition, r.Translation?.Translation, r.Translation?.Explanation,
                r.Translation?.IsReviewed ?? false,
                r.Norm?.Slug, r.Norm is null ? null : r.Norm.Number ?? r.Norm.SourceId,
                r.Norm is null ? null : $"{r.Norm.Designation} {LawNames.DisplayAbbreviation(r.Norm.OfficialAbbreviation, r.Norm.Abbreviation)}"))
            .OrderBy(e => e.Term, GermanOrder)
            .ToList();
    }

    /// <summary>Когда импорт последний раз сверял законы с gesetze-im-internet.de (для подвала и главной).</summary>
    public async Task<DateTimeOffset?> GetLastUpdateAsync(CancellationToken ct) =>
        await db.Laws.AsNoTracking().MaxAsync(l => (DateTimeOffset?)(l.LastCheckedAt ?? l.LastImportedAt), ct);

    /// <summary>Число законов и записи для главной: законы по адресам в заданном порядке (несуществующие пропускаются).</summary>
    public async Task<(int LawCount, IReadOnlyList<LawDirectoryEntry> Laws)> GetHomeLawsAsync(IReadOnlyList<string> slugs, CancellationToken ct)
    {
        var count = await db.Laws.CountAsync(ct);
        var rows = await db.Laws.AsNoTracking()
            .Where(l => slugs.Contains(l.Slug))
            .Select(l => new { l.Slug, l.Abbreviation, l.OfficialAbbreviation, l.Title, l.ShortTitle, l.Kind, l.Area })
            .ToListAsync(ct);
        var bySlug = rows.ToDictionary(r => r.Slug);
        var laws = slugs.Where(bySlug.ContainsKey).Select(s => bySlug[s])
            .Select(l => new LawDirectoryEntry(l.Slug, LawNames.DisplayAbbreviation(l.OfficialAbbreviation, l.Abbreviation),
                LawNames.DisplayTitle(l.ShortTitle ?? l.Title), l.Kind, l.Area))
            .ToList();
        return (count, laws);
    }

    public Task<LawHeader?> GetLawAsync(string slug, CancellationToken ct) =>
        db.Laws.AsNoTracking()
            .Where(l => l.Slug == slug)
            .Select(l => new LawHeader(l.Id, l.Slug, LawNames.DisplayAbbreviation(l.OfficialAbbreviation, l.Abbreviation),
                LawNames.DisplayTitle(l.Title), l.ShortTitle,
                l.Area, l.AreaSource, l.EnactedOn, l.PublicationReference, l.StatusNote, l.LastCheckedAt ?? l.LastImportedAt, l.SourceSlug))
            .SingleOrDefaultAsync(ct);

    /// <summary>
    /// Постановления, изданные на основании закона: в их Eingangsformel есть ссылка на норму этого закона
    /// («Auf Grund des § 13 des Mindestlohngesetzes verordnet …»). По алфавиту сокращений.
    /// </summary>
    public async Task<IReadOnlyList<LawDirectoryEntry>> GetOrdinancesBasedOnAsync(int lawId, CancellationToken ct)
    {
        var ids = await db.Database.SqlQuery<int>($"""
            SELECT DISTINCT ol."Id" AS "Value"
            FROM "Norms" tn
            JOIN "CrossReferences" r ON r."TargetNormId" = tn."Id"
            JOIN "Subsections" s ON s."Id" = r."SourceSubsectionId"
            JOIN "NormVersions" v ON v."Id" = s."NormVersionId" AND v."ValidTo" IS NULL
            JOIN "Norms" n ON n."Id" = v."NormId" AND n."Number" = 'eingangsformel'
            JOIN "Laws" ol ON ol."Id" = n."LawId" AND ol."Kind" = 'Ordinance'
            WHERE tn."LawId" = {lawId} AND ol."Id" <> {lawId}
            """).ToListAsync(ct);
        var laws = await db.Laws.AsNoTracking()
            .Where(l => ids.Contains(l.Id))
            .Select(l => new { l.Slug, l.Abbreviation, l.OfficialAbbreviation, l.Title, l.Kind, l.Area })
            .ToListAsync(ct);
        return laws
            .Select(l => new LawDirectoryEntry(l.Slug, LawNames.DisplayAbbreviation(l.OfficialAbbreviation, l.Abbreviation),
                LawNames.DisplayTitle(l.Title), l.Kind, l.Area))
            .OrderBy(l => l.Abbreviation, GermanOrder)
            .ToList();
    }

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

    /// <summary>Есть ли в базе действующая норма закона с таким адресом (для перекрёстных строк, <see cref="RelatedNorms"/>).</summary>
    public async Task<bool> NormExistsAsync(string slug, string segment, CancellationToken ct) =>
        await db.Laws.AsNoTracking().Where(l => l.Slug == slug)
            .AnyAsync(l => l.Norms.Any(n => (n.Number == segment || n.SourceId == segment) && n.Versions.Any(v => v.ValidTo == null)), ct);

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
