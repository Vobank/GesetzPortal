using System.Text;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Import;
using Microsoft.Extensions.Logging;

namespace GesetzPortal.Infrastructure.EurLex;

/// <summary>Итог загрузки акта ЕС: какая редакция взята, какие исправления доприменены и что с каждой правкой.</summary>
public sealed record EurLexImportReport(
    string Celex,
    string Source,
    string? ConsolidationDate,
    IReadOnlyList<EurLexModifier> Included,
    IReadOnlyList<string> OtherLanguagesOnly,
    IReadOnlyList<(string Corrigendum, CorrigendumResult Result)> Applied,
    LawImportResult Import);

/// <summary>
/// Загрузка акта ЕС в актуальной редакции (D45b): последняя сводная редакция Бюро публикаций (в ней учтены изменения и
/// исправления, перечисленные в её шапке) плюс немецкие исправления, которые в неё ещё не вошли, — применяются программой
/// (<see cref="EurLexCorrigendum"/>). Исправления только на других языках немецкий текст не меняют. Нет сводной — исходная
/// публикация в Официальном журнале и все немецкие исправления.
/// </summary>
public sealed class EurLexUpdater(EurLexClient client, LawImporter importer, ILogger<EurLexUpdater> logger)
{
    public async Task<EurLexImportReport?> ImportAsync(string celex, bool reparse, CancellationToken ct)
    {
        var versions = await client.QueryVersionsAsync(celex, ct);
        var consolidated = EurLexClient.LatestConsolidated(versions);
        var source = consolidated ?? celex;
        var xhtml = await client.DownloadXhtmlAsync(source, ct);
        if (xhtml is null && consolidated is not null) { source = celex; xhtml = await client.DownloadXhtmlAsync(celex, ct); }
        if (xhtml is null) { logger.LogWarning("Акт ЕС {Celex} не найден", celex); return null; }

        EurLexDocument doc;
        using (var stream = new MemoryStream(xhtml)) doc = EurLexParser.ParseDocument(stream);
        var included = doc.Modifiers.Where(m => m.IsCorrigendum).Select(m => m.Celex).ToHashSet(StringComparer.Ordinal);

        var law = doc.Law;
        var hashSource = new List<byte[]> { xhtml };
        var applied = new List<(string, CorrigendumResult)>();
        var appliedCelex = new List<string>();
        var otherLanguages = new List<string>();
        foreach (var corrigendum in EurLexClient.Corrigenda(versions).Where(c => !included.Contains(c)))
        {
            var bytes = await client.DownloadXhtmlAsync(corrigendum, ct);
            if (bytes is null) { otherLanguages.Add(corrigendum); continue; }   // немецкого текста нет — исправление других языков
            IReadOnlyList<CorrigendumItem> items;
            using (var stream = new MemoryStream(bytes)) items = EurLexCorrigendum.Parse(stream);
            var (corrected, results) = EurLexCorrigendum.Apply(law, items);
            law = corrected;
            hashSource.Add(bytes);
            appliedCelex.Add(corrigendum);
            applied.AddRange(results.Select(r => (corrigendum, r)));
            foreach (var r in results.Where(r => r.Outcome == CorrigendumOutcome.NotFound))
                logger.LogWarning("Исправление {Corrigendum}: не найдено место «{Location}» — проверить вручную", corrigendum, r.Item.Location);
        }

        law = law with
        {
            StatusNote = doc.IsConsolidated
                ? EurLexDocument.ConsolidatedNote(doc.ConsolidationDate, doc.Modifiers, appliedCelex)
                : appliedCelex.Count > 0
                    ? "Ursprüngliche Fassung aus dem Amtsblatt der EU (Quelle: EUR-Lex) mit eingearbeiteten Berichtigungen "
                      + string.Join(", ", appliedCelex) + ". Rechtsverbindlich ist nur das Amtsblatt der EU."
                    : law.StatusNote,
        };
        var combined = hashSource.SelectMany(b => b).ToArray();
        var result = await importer.ImportSourceAsync(LawSources.EurLexSourceSlug(celex), combined, reparse, _ => law, null, ct);
        logger.LogInformation("Акт ЕС {Celex}: {Source}{Date}; исправлений доприменено {Applied}; {Result}", celex, source,
            doc.ConsolidationDate is { } d ? " от " + d : "", appliedCelex.Count, result);
        return new EurLexImportReport(celex, source, doc.ConsolidationDate, doc.Modifiers, otherLanguages, applied, result);
    }

    /// <summary>Отчёт для владельца по итогам загрузки (Markdown).</summary>
    public static string Markdown(IReadOnlyList<EurLexImportReport> reports)
    {
        var md = new StringBuilder();
        foreach (var r in reports)
        {
            md.AppendLine($"## {EurLexCelex.Abbreviation(r.Celex) ?? r.Celex}").AppendLine();
            md.AppendLine($"- Взято: `{r.Source}`" + (r.ConsolidationDate is { } d ? $" — сводная редакция Бюро публикаций от {d}" : " — исходная публикация"));
            var amendments = r.Included.Where(m => !m.IsCorrigendum).ToList();
            if (amendments.Count > 0)
                md.AppendLine("- Изменения в ней: " + string.Join(", ", amendments.Select(m => $"{m.Marker} — {m.Name}")));
            var corrections = r.Included.Where(m => m.IsCorrigendum).ToList();
            if (corrections.Count > 0)
                md.AppendLine("- Исправления в ней: " + string.Join(", ", corrections.Select(m => $"{m.Marker} — `{m.Celex}`")));
            if (r.Applied.Count > 0)
            {
                md.AppendLine("- Исправления, которых в ней ещё нет, — применены программой:");
                foreach (var (corrigendum, result) in r.Applied)
                    md.AppendLine($"  - `{corrigendum}`, {result.Item.Location}: {Outcome(result.Outcome)}");
            }
            if (r.OtherLanguagesOnly.Count > 0)
                md.AppendLine("- Исправления только других языков (немецкий текст не меняют): " + string.Join(", ", r.OtherLanguagesOnly.Select(c => $"`{c}`")));
            md.AppendLine();
        }
        return md.ToString();
    }

    private static string Outcome(CorrigendumOutcome o) => o switch
    {
        CorrigendumOutcome.Applied => "применено",
        CorrigendumOutcome.AppliedPlain => "применено (абзац показан без списка)",
        CorrigendumOutcome.NotLoaded => "не касается загруженного текста (соображения, приложения)",
        _ => "**не найдено — проверить вручную**",
    };
}
