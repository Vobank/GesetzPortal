using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>Прогрев индексов поиска в кэш системы (D49a): <c>pg_prewarm(…, 'read')</c>; null — нет расширения.</summary>
public static class DatabasePrewarm
{
    /// <summary>Что читает поиск: индексы векторов (абзацы и паспорта), полнотекстовые индексы и таблицы.</summary>
    public static readonly string[] Relations =
    [
        "IX_SubsectionEmbeddings_Embedding", "IX_TranslatedNormTitles_Embedding", "Subsections", "TranslatedNormTitles",
        "IX_Subsections_SearchVector", "IX_TranslatedNormTitles_SearchVector", "SubsectionEmbeddings", "Norms", "NormVersions", "Laws",
    ];

    /// <returns>Сколько мегабайт прочитано; null — расширения pg_prewarm нет (миграция PgPrewarm не применена).</returns>
    public static async Task<long?> RunAsync(GesetzPortalDbContext db, CancellationToken ct)
    {
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(10));
        if (!await db.Database.SqlQueryRaw<int>("SELECT 1 AS \"Value\" FROM pg_extension WHERE extname = 'pg_prewarm'").AnyAsync(ct))
            return null;
        long blocks = 0;
        foreach (var relation in Relations)
            blocks += await db.Database.SqlQueryRaw<long>("SELECT coalesce(pg_prewarm(to_regclass({0}), 'read'), 0) AS \"Value\"", "\"" + relation + "\"")
                .SingleAsync(ct);
        return blocks * 8 / 1024;
    }
}
