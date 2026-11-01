using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;

namespace GesetzPortal.Ai.Consultation;

/// <summary>Ссылка из ответа модели после проверки по базе.</summary>
/// <param name="Exists">Норма с таким номером есть в названном законе (действующая редакция).</param>
/// <param name="InContext">Норма была среди показанных модели (правило «только по найденным нормам»).</param>
/// <param name="Unclear">Закон не назван ("§ 573" без "BGB") — проверить нельзя.</param>
public sealed record CheckedCitation(string Text, string? LawSlug, string? Segment, bool Exists, bool InContext, bool Unclear);

/// <summary>
/// Проверка ссылок в ответе (решение D2, третий уровень): каждая "§ N Gesetz" из ответа ищется в базе.
/// Ссылка, которой нет, — выдуманная; ссылка не из показанных норм — нарушение правила «только по найденным».
/// </summary>
public static class CitationChecker
{
    /// <param name="resolve">Закон (сокращение, как в ответе) + вид + номер → (slug, сегмент) или null, если такой нормы нет.</param>
    public static IReadOnlyList<CheckedCitation> Check(
        string answer,
        IReadOnlyList<ContextNorm> context,
        Func<string, NormKind, string, (string LawSlug, string Segment, int NormId)?> resolve)
    {
        var result = new List<CheckedCitation>();
        var seen = new HashSet<string>();

        foreach (var r in ReferenceExtractor.Extract(answer))
        {
            if (r.IsExternal) continue; // акты ЕС модель цитировать может, их в базе нет

            var label = r.LawAbbreviation is { } a ? $"{Designation(r)} {a}" : Designation(r);
            if (!seen.Add($"{r.Kind}|{r.NormNumber}|{r.LawAbbreviation}|{r.LawName}")) continue;

            if (r.LawAbbreviation is not { } abbreviation)
            {
                result.Add(new CheckedCitation(label, null, null, Exists: false, InContext: false, Unclear: true));
                continue;
            }

            var found = resolve(abbreviation, r.Kind, r.NormNumber);
            var inContext = found is { } f && context.Any(c => c.NormId == f.NormId);
            result.Add(new CheckedCitation(label, found?.LawSlug, found?.Segment, found is not null, inContext, Unclear: false));
        }
        return result;
    }

    private static string Designation(GiiReference r) => r.Kind == NormKind.Article ? $"Art. {r.NormNumber}" : $"§ {r.NormNumber}";
}
