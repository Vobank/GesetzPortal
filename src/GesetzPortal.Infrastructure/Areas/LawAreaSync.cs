using System.Text.Json;
using System.Text.Json.Serialization;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Areas;

/// <summary>Запись файла отраслей (law-areas.json).</summary>
/// <param name="Law">Адрес закона на сайте (<see cref="Law.Slug"/>).</param>
/// <param name="Area">Отрасль; <see cref="LegalArea.Unclassified"/> — модель не уверена, нужен человек.</param>
/// <param name="Source">Откуда: ParentLaw, TitleRule, Model, Reviewed.</param>
/// <param name="Note">Пояснение: закон-основание, правило или ответ модели («unsure: Economy»).</param>
public sealed record LawAreaFileEntry(string Law, LegalArea Area, LegalAreaSource Source, string? Note = null);

/// <summary>Итог переноса в базу.</summary>
public sealed record LawAreaSyncResult(int Applied, int Unchanged, IReadOnlyList<string> MissingLaws);

/// <summary>
/// Отрасли всех законов (решение Q18) хранятся в файле <c>Areas/law-areas.json</c> (встроен в сборку): его готовит
/// программа Eval (<c>classify-areas</c>: правила, затем локальная модель), его удобно проверять и править. Импортёр
/// переносит файл в базу после каждого прогона. Справочник <see cref="LawCatalog"/> (ручная разметка) важнее файла;
/// законы, которых нет ни там, ни в файле (новые после последнего расчёта), — «не определена».
/// </summary>
public sealed class LawAreaSync(GesetzPortalDbContext db)
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static IReadOnlyList<LawAreaFileEntry> LoadEmbedded()
    {
        var assembly = typeof(LawAreaSync).Assembly;
        var name = assembly.GetManifestResourceNames().SingleOrDefault(n => n.EndsWith("law-areas.json", StringComparison.Ordinal));
        if (name is null) return [];
        using var stream = assembly.GetManifestResourceStream(name)!;
        return Parse(stream);
    }

    public static IReadOnlyList<LawAreaFileEntry> Parse(Stream stream) =>
        JsonSerializer.Deserialize<List<LawAreaFileEntry>>(stream, Json) ?? [];

    /// <summary>Файл — по строке на закон: удобно смотреть изменения в git.</summary>
    public static string Serialize(IEnumerable<LawAreaFileEntry> entries) =>
        "[\n" + string.Join(",\n", entries.OrderBy(e => e.Law, StringComparer.Ordinal)
            .Select(e => "  " + JsonSerializer.Serialize(e, Json))) + "\n]\n";

    public async Task<LawAreaSyncResult> SyncAsync(IReadOnlyList<LawAreaFileEntry> entries, CancellationToken ct)
    {
        var bySlug = entries.GroupBy(e => e.Law, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);
        var laws = await db.Laws.ToListAsync(ct);
        int applied = 0, unchanged = 0;
        foreach (var law in laws)
        {
            var catalog = LawCatalog.AreaFor(law.OfficialAbbreviation, law.Abbreviation);
            var (area, source) = catalog != LegalArea.Unclassified
                ? (catalog, LegalAreaSource.Catalog)
                : bySlug.TryGetValue(law.Slug, out var e) ? (e.Area, e.Source) : (LegalArea.Unclassified, LegalAreaSource.None);
            if (law.Area == area && law.AreaSource == source) { unchanged++; continue; }
            law.Area = area;
            law.AreaSource = source;
            applied++;
        }
        await db.SaveChangesAsync(ct);
        var known = laws.Select(l => l.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new LawAreaSyncResult(applied, unchanged, bySlug.Keys.Where(k => !known.Contains(k)).Order().ToList());
    }

    private sealed class ParentRow
    {
        public int Ordinance { get; set; }
        public int Parent { get; set; }
        public int Refs { get; set; }
    }

    /// <summary>
    /// Закон-основание постановлений: закон, на нормы которого больше всего ссылок в Eingangsformel («Auf Grund des § 13
    /// des Mindestlohngesetzes verordnet …»). При равенстве — закон с бо́льшим «весом» (S11). Служебные упоминания
    /// (<see cref="LawAreaRules.GenericParentSlugs"/>) не считаются. Ключ — Id постановления, значение — Id закона.
    /// </summary>
    public static async Task<Dictionary<int, int>> ParentLawsAsync(GesetzPortalDbContext db, CancellationToken ct)
    {
        var generic = LawAreaRules.GenericParentSlugs.ToArray();
        var rows = await db.Database.SqlQuery<ParentRow>($"""
            SELECT ol."Id" AS "Ordinance", tl."Id" AS "Parent", count(*)::int AS "Refs"
            FROM "Laws" ol
            JOIN "Norms" n ON n."LawId" = ol."Id" AND n."Number" = 'eingangsformel'
            JOIN "NormVersions" v ON v."NormId" = n."Id" AND v."ValidTo" IS NULL
            JOIN "Subsections" s ON s."NormVersionId" = v."Id"
            JOIN "CrossReferences" r ON r."SourceSubsectionId" = s."Id"
            JOIN "Norms" tn ON tn."Id" = r."TargetNormId"
            JOIN "Laws" tl ON tl."Id" = tn."LawId"
            WHERE ol."Kind" = 'Ordinance' AND tl."Id" <> ol."Id" AND NOT (tl."Slug" = ANY({generic}))
            GROUP BY ol."Id", tl."Id"
            """).ToListAsync(ct);
        var importance = await db.Laws.AsNoTracking().ToDictionaryAsync(l => l.Id, l => l.CitingLawCount, ct);
        return rows.GroupBy(r => r.Ordinance).ToDictionary(
            g => g.Key,
            g => g.OrderByDescending(r => r.Refs).ThenByDescending(r => importance.GetValueOrDefault(r.Parent)).ThenBy(r => r.Parent).First().Parent);
    }
}
