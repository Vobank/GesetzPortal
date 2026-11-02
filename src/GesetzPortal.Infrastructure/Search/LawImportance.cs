using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>
/// «Вес» закона для поиска на сайте (решение S11): сколько других законов ссылаются на его нормы
/// (<see cref="Core.Laws.Law.CitingLawCount"/>). На BGB ссылаются ~430 законов, на ZPO ~310, на PatG ~50,
/// на узкие процессуальные законы и большинство постановлений — единицы или никто.
/// </summary>
/// <remarks>
/// Считаются разные ссылающиеся законы, а не ссылки: закон с тысячей ссылок на себя самого или одно постановление
/// с сотней ссылок на свой закон вес почти не меняют. Ссылки — только распознанные разбором: ссылки по полному названию
/// вида «des Gesetzes über Ordnungswidrigkeiten» пока не распознаются, у таких законов вес занижен (known-issues).
/// </remarks>
public sealed class LawImportance(GesetzPortalDbContext db)
{
    /// <summary>Пересчёт для всех законов одним запросом (~1 с на 313 тыс. ссылок).</summary>
    public const string RecalculateSql = """
        UPDATE "Laws" l SET "CitingLawCount" = coalesce(c.citing, 0)
        FROM "Laws" l2
        LEFT JOIN (
            SELECT tn."LawId" AS law, count(DISTINCT sn."LawId")::int AS citing
            FROM "CrossReferences" r
            JOIN "Norms" tn ON tn."Id" = r."TargetNormId"
            JOIN "Subsections" s ON s."Id" = r."SourceSubsectionId"
            JOIN "NormVersions" v ON v."Id" = s."NormVersionId" AND v."ValidTo" IS NULL
            JOIN "Norms" sn ON sn."Id" = v."NormId"
            WHERE sn."LawId" <> tn."LawId"
            GROUP BY tn."LawId") c ON c.law = l2."Id"
        WHERE l2."Id" = l."Id" AND l."CitingLawCount" IS DISTINCT FROM coalesce(c.citing, 0)
        """;

    /// <summary>Число ссылающихся законов, при котором вес полный (ZPO, AO, StGB и выше).</summary>
    public const int FullWeightCount = 250;

    public async Task<int> RecalculateAsync(CancellationToken ct) =>
        await db.Database.ExecuteSqlRawAsync(RecalculateSql, ct);

    /// <summary>
    /// Множитель оценки нормы: 1 + <paramref name="weight"/> × log(1 + n) / log(1 + <see cref="FullWeightCount"/>),
    /// не больше 1 + weight. Логарифм — чтобы разница между 0 и 20 ссылающимися законами значила больше,
    /// чем между 250 и 430.
    /// </summary>
    public static double Factor(int citingLawCount, double weight)
    {
        if (weight <= 0 || citingLawCount <= 0) return 1;
        var share = Math.Min(1, Math.Log(1 + citingLawCount) / Math.Log(1 + FullWeightCount));
        return 1 + weight * share;
    }
}
