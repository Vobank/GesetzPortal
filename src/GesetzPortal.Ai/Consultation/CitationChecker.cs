using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;

namespace GesetzPortal.Ai.Consultation;

/// <summary>Как ссылка из ответа соотносится с базой и с показанными модели нормами.</summary>
public enum CitationKind
{
    /// <summary>Норма была среди показанных модели.</summary>
    Shown,
    /// <summary>Норма не показывалась, но на неё ссылается текст показанных норм (модель повторила ссылку из текста).</summary>
    MentionedInShown,
    /// <summary>Норма существует, но не показывалась и в показанных не упоминается — нарушение правила «только по найденным».</summary>
    Outside,
    /// <summary>Закон есть в базе, а нормы с таким номером нет — выдуманная ссылка.</summary>
    Invented,
    /// <summary>Закона нет в базе (загружено только ядро) — проверить нельзя.</summary>
    LawNotLoaded,
    /// <summary>Номер без закона ("§ 5") — обычно в немецкой цитате; проверить нельзя.</summary>
    NoLaw,
}

/// <summary>Ссылка из ответа модели после проверки.</summary>
public sealed record CheckedCitation(string Text, string? LawSlug, string? Segment, CitationKind Kind)
{
    public bool Exists => Kind is CitationKind.Shown or CitationKind.MentionedInShown or CitationKind.Outside;
}

/// <summary>
/// Проверка ссылок в ответе (решение D2, третий уровень): каждая "§ N Gesetz" из ответа ищется в базе.
/// </summary>
public static class CitationChecker
{
    /// <param name="lawKnown">Закон с таким сокращением есть в базе.</param>
    /// <param name="resolve">Закон (сокращение) + вид + номер → норма, или null, если такой нормы в законе нет.</param>
    /// <param name="mentionedInShown">Нормы, на которые ссылается текст показанных норм (распознанные связи).</param>
    public static IReadOnlyList<CheckedCitation> Check(
        string answer,
        IReadOnlyList<ContextNorm> context,
        Func<string, bool> lawKnown,
        Func<string, NormKind, string, (string LawSlug, string Segment, int NormId)?> resolve,
        IReadOnlySet<int> mentionedInShown)
    {
        var result = new List<CheckedCitation>();
        var seen = new HashSet<string>();
        var shown = context.Select(c => c.NormId).ToHashSet();

        foreach (var r in ReferenceExtractor.Extract(answer))
        {
            if (r.IsExternal) continue; // акты ЕС модель цитировать может, их в базе нет
            if (!seen.Add($"{r.Kind}|{r.NormNumber}|{r.LawAbbreviation}|{r.LawName}")) continue;

            var designation = r.Kind == NormKind.Article ? $"Art. {r.NormNumber}" : $"§ {r.NormNumber}";
            if (r.LawAbbreviation is not { } abbreviation)
            {
                result.Add(new CheckedCitation(designation, null, null, CitationKind.NoLaw));
                continue;
            }

            var label = $"{designation} {abbreviation}";
            if (!lawKnown(abbreviation))
            {
                result.Add(new CheckedCitation(label, null, null, CitationKind.LawNotLoaded));
                continue;
            }

            if (resolve(abbreviation, r.Kind, r.NormNumber) is not { } found)
            {
                result.Add(new CheckedCitation(label, null, null, CitationKind.Invented));
                continue;
            }

            var kind = shown.Contains(found.NormId) ? CitationKind.Shown
                : mentionedInShown.Contains(found.NormId) ? CitationKind.MentionedInShown
                : CitationKind.Outside;
            result.Add(new CheckedCitation(label, found.LawSlug, found.Segment, kind));
        }
        return result;
    }
}
