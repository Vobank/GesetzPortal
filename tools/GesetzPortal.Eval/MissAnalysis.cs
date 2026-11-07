using System.Text;
using System.Text.Json;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector;

/// <summary>
/// Разбор промахов поиска (задание владельца 06.11.2026): по каждому вопросу — как на странице сайта (20 результатов,
/// переписывание выключено, как на сервере), место нужной нормы в первых 5 / 10 / 20, верный ли закон в первых 5, что
/// нашлось вместо неё; для нужной нормы — насколько она близка к вопросу по смыслу (место среди всех норм по ближайшему
/// абзацу и по русскому «паспорту») и сам паспорт. Ничего не меняет, только читает базу.
///   dotnet run --project tools/GesetzPortal.Eval -- miss-analysis &lt;отчёт.md&gt; &lt;вопросы.json&gt; [&lt;вопросы.json&gt; …]
/// </summary>
static class MissAnalysis
{
    public static async Task<int> RunAsync(GesetzPortalDbContext db, LawSearch search, string reportPath, IEnumerable<string> files)
    {
        var questions = new List<(string Set, string Id, string Text, string[] Expected)>();
        var noBasis = new List<(string Id, string Text)>(); // основания в базе нет — что показывает сайт (не в счёте)
        var tagsOf = new Dictionary<string, string[]>();     // «tags»: translit, layout — отдельные строки итога
        foreach (var f in files)
            foreach (var q in JsonDocument.Parse(await File.ReadAllTextAsync(f)).RootElement.EnumerateArray())
            {
                var qid = q.GetProperty("id").GetString()!;
                if (q.TryGetProperty("tags", out var tg)) tagsOf[qid] = [.. tg.EnumerateArray().Select(x => x.GetString()!)];
                if (q.TryGetProperty("expectNoBasis", out var nb) && nb.GetBoolean())
                {
                    noBasis.Add((qid, q.GetProperty("question").GetString()!));
                    continue;
                }
                questions.Add((Path.GetFileNameWithoutExtension(f), qid, q.GetProperty("question").GetString()!,
                    [.. q.GetProperty("expected").EnumerateArray().Select(e => e.GetString()!)]));
            }

        var conn = (NpgsqlConnection)db.Database.GetDbConnection();
        await conn.OpenAsync();
        var rows = new StringBuilder();
        var details = new StringBuilder();
        var totals = new Dictionary<string, int[]>(); // набор → [вопросов, в5, в10, в20, закон в 5]
        foreach (var (set, id, text, expected) in questions)
        {
            var r = await search.SearchAsync(text, 20, CancellationToken.None, scope: SearchScope.AllLaws);
            var found = r.Hits.Where(h => !h.BySynonym).ToList();
            int Rank(IEnumerable<SearchHit> hits) =>
                hits.Select((h, i) => (h, i)).FirstOrDefault(x => expected.Contains($"{x.h.LawSlug}/{x.h.Segment}")).h is null
                    ? 0 : hits.Select((h, i) => (h, i)).First(x => expected.Contains($"{x.h.LawSlug}/{x.h.Segment}")).i + 1;
            var rank = Rank(found);
            var laws = expected.Select(e => e.Split('/')[0]).ToHashSet();
            var lawIn5 = found.Take(5).Any(h => laws.Contains(h.LawSlug));
            var inDictionary = (r.DictionaryNormIds ?? []).Count > 0 && await AnyExpectedAsync(conn, expected, r.DictionaryNormIds!);
            foreach (var key in new[] { set }.Concat(tagsOf.GetValueOrDefault(id, []).Select(tag => "  в т. ч. " + tag)))
            {
                var t = totals.TryGetValue(key, out var a) ? a : totals[key] = new int[5];
                t[0]++; if (rank is > 0 and <= 5) t[1]++; if (rank is > 0 and <= 10) t[2]++; if (rank > 0) t[3]++; if (lawIn5) t[4]++;
            }

            // Нужная норма по смыслу: место среди всех норм по ближайшему абзацу и среди паспортов
            var vector = new Vector(r.QueryEmbedding!.ToArray());
            var meaning = new List<string>();
            foreach (var e in expected)
            {
                var (law, seg) = (e.Split('/')[0], e.Split('/')[1]);
                var m = await MeaningRankAsync(conn, vector, law, seg);
                meaning.Add($"{e}: абзац {m.Distance:F3} (место {m.Rank}), паспорт {(m.PassportDistance is { } pd ? $"{pd:F3} (место {m.PassportRank})" : "нет")}");
            }
            var top5 = string.Join("; ", found.Take(5).Select(h => $"{h.Citation}{(h.NormTitle is { } nt ? " " + Short(nt) : "")}"));
            var passport = await PassportAsync(conn, expected[0]);
            rows.Append($"| {id} | {(rank == 0 ? ">20" : rank)} | {(rank is > 0 and <= 10 ? "да" : "нет")} | {(rank > 0 ? "да" : "нет")} | " +
                        $"{(lawIn5 ? "да" : "нет")} | {(inDictionary ? "да" : "нет")} | {Escape(top5)} |\n");
            details.Append($"### {id} ({set})\n\n«{text}»\n\nНужно: {string.Join(", ", expected)}. Место на странице: {(rank == 0 ? "нет в 20" : rank)}.\n\n");
            details.Append("Первые 10: " + string.Join("; ", found.Take(10).Select((h, i) => $"{i + 1}. {h.Citation}{(h.NormTitle is { } nt ? " " + Short(nt) : "")} [{Sources(h)}]")) + "\n\n");
            details.Append("По смыслу (косинусное расстояние, меньше — ближе; место среди всех норм): " + string.Join("; ", meaning) + "\n\n");
            details.Append($"Паспорт {expected[0]}: {passport ?? "нет"}\n\n");
            if (r.Rewritten is { } rewritten) details.Append($"Переписано моделью: «{rewritten}»\n\n");
            if (r.Terms.Count > 0) details.Append("Слова словаря: " + string.Join(", ", r.Terms.Select(s => s.Matched + " → " + s.Term)) + "\n\n");
        }

        var noBasisRows = new StringBuilder();
        foreach (var (id, text) in noBasis)
        {
            var r = await search.SearchAsync(text, 20, CancellationToken.None, scope: SearchScope.AllLaws);
            var defaults = new SearchOptions();
            var relevant = r.HasRelevantHits(defaults.MaxRelevantDistance, defaults.MaxRelevantRewrittenDistance);
            noBasisRows.Append($"| {id} | {(relevant ? "нормы как подходящие" : "«Подходящих норм не нашли»")} | {r.MeaningCloseness:F3} | " +
                               $"{Escape(string.Join("; ", r.Hits.Where(h => !h.BySynonym).Take(5).Select(h => h.Citation.ToString())))} |\n");
        }

        var head = new StringBuilder("| Набор | Вопросов | В первых 5 | В первых 10 | В первых 20 | Верный закон в первых 5 |\n|---|---|---|---|---|---|\n");
        foreach (var (set, t) in totals)
            head.Append($"| {set} | {t[0]} | {t[1]} | {t[2]} | {t[3]} | {t[4]} |\n");
        var report = "# Разбор поиска (как на сайте: 20 результатов, без переписывания)\n\n" + head +
                     "\n## Все вопросы\n\n| № | Место | В 10 | В 20 | Закон в 5 | Норма в словаре | Первые 5 |\n|---|---|---|---|---|---|---|\n" + rows +
                     (noBasis.Count == 0 ? "" : "\n## Основания в базе нет (не в счёте) — что показывает сайт\n\n" +
                        "| № | Что видит человек | Близость пяти ближайших (порог 0,52) | Первые 5 |\n|---|---|---|---|\n" + noBasisRows) +
                     "\n## Подробно\n\n" + details;
        await File.WriteAllTextAsync(reportPath, report);
        Console.WriteLine(head);
        return 0;
    }

    private static string Short(string s) => s.Length > 45 ? s[..45] + "…" : s;
    private static string Escape(string s) => s.Replace("|", "/");
    private static string Sources(SearchHit h) =>
        string.Join("+", new[] { h.ByMeaning ? "смысл" : null, h.ByText ? "слова" : null, h.ByCitation ? "ссылка" : null }.OfType<string>())
        + (h.MeaningDistance is { } d ? $" {d:F2}" : "") + (h.IsMainLaw ? " гл." : "");

    private static async Task<bool> AnyExpectedAsync(NpgsqlConnection conn, string[] expected, IReadOnlyList<int> ids)
    {
        await using var cmd = new NpgsqlCommand("""
            SELECT count(*) FROM "Norms" n JOIN "Laws" l ON l."Id" = n."LawId"
            WHERE n."Id" = ANY(@ids) AND (l."Slug" || '/' || n."Number") = ANY(@exp)
            """, conn);
        cmd.Parameters.AddWithValue("ids", ids.ToArray());
        cmd.Parameters.AddWithValue("exp", expected);
        return (long)(await cmd.ExecuteScalarAsync())! > 0;
    }

    private sealed record Meaning(double Distance, long Rank, double? PassportDistance, long? PassportRank);

    /// <summary>Расстояние ближайшего абзаца нормы до вопроса и сколько норм (действующих) ближе — точным перебором.</summary>
    private static async Task<Meaning> MeaningRankAsync(NpgsqlConnection conn, Vector v, string law, string seg)
    {
        await using var cmd = new NpgsqlCommand("""
            WITH d AS (
                SELECT v."NormId", min(e."Embedding" <=> @v) AS dist
                FROM "SubsectionEmbeddings" e
                JOIN "Subsections" s ON s."Id" = e."SubsectionId"
                JOIN "NormVersions" v ON v."Id" = s."NormVersionId" AND v."ValidTo" IS NULL
                GROUP BY v."NormId"),
            target AS (SELECT n."Id" FROM "Norms" n JOIN "Laws" l ON l."Id" = n."LawId" WHERE l."Slug" = @law AND n."Number" = @seg),
            p AS (SELECT t."NormId", t."Embedding" <=> @v AS dist FROM "TranslatedNormTitles" t WHERE t."LanguageCode" = 'ru' AND t."Embedding" IS NOT NULL)
            SELECT (SELECT dist FROM d WHERE "NormId" IN (SELECT "Id" FROM target)),
                   (SELECT count(*) FROM d WHERE dist < (SELECT dist FROM d WHERE "NormId" IN (SELECT "Id" FROM target))) + 1,
                   (SELECT dist FROM p WHERE "NormId" IN (SELECT "Id" FROM target)),
                   (SELECT count(*) FROM p WHERE dist < (SELECT dist FROM p WHERE "NormId" IN (SELECT "Id" FROM target))) + 1
            """, conn);
        cmd.CommandTimeout = 300;
        cmd.Parameters.AddWithValue("v", v);
        cmd.Parameters.AddWithValue("law", law);
        cmd.Parameters.AddWithValue("seg", seg);
        await using var rd = await cmd.ExecuteReaderAsync();
        await rd.ReadAsync();
        return new Meaning(rd.IsDBNull(0) ? double.NaN : rd.GetDouble(0), rd.IsDBNull(1) ? 0 : rd.GetInt64(1),
            rd.IsDBNull(2) ? null : rd.GetDouble(2), rd.IsDBNull(2) ? null : rd.GetInt64(3));
    }

    private static async Task<string?> PassportAsync(NpgsqlConnection conn, string expected)
    {
        await using var cmd = new NpgsqlCommand("""
            SELECT t."Text" FROM "TranslatedNormTitles" t JOIN "Norms" n ON n."Id" = t."NormId" JOIN "Laws" l ON l."Id" = n."LawId"
            WHERE t."LanguageCode" = 'ru' AND (l."Slug" || '/' || n."Number") = @e
            """, conn);
        cmd.Parameters.AddWithValue("e", expected);
        return await cmd.ExecuteScalarAsync() as string;
    }
}
