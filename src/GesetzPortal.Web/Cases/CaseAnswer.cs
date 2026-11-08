using System.Text.Json;
using GesetzPortal.Ai.Consultation;
using GesetzPortal.Core.Cases;
using GesetzPortal.Infrastructure.Cases;
using GesetzPortal.Web.Consultation;

namespace GesetzPortal.Web.Cases;

/// <summary>Разобранный ответ для показа (страница вопроса и «дело»).</summary>
public sealed record RenderedAnswer(AnswerSections Sections, AnswerHtml Html, IReadOnlyList<ContextNorm> Cited, IReadOnlyList<ContextNorm> Other);

/// <summary>
/// Ответ консультации ↔ раздел «дела» (Q28): что сохраняется (текст ответа, показанные нормы с текстом, проверенные
/// ссылки) и как из этого снова строится тот же вид, что на странице вопроса.
/// </summary>
public static class CaseAnswer
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Сколько знаков вывода прошлого ответа показывать модели при уточнении.</summary>
    public const int ShortAnswerChars = 600;

    public static NewCaseEntry ToEntry(string question, ConsultationResult result, bool charged) =>
        new(question, result.Status.ToString(), result.Text,
            JsonSerializer.Serialize(result.Context.Norms, Json), JsonSerializer.Serialize(result.Citations, Json),
            result.Model, charged);

    /// <summary>Как страница вопроса: нормы, на которые ответ ссылается, — сверху колонки, остальные — свёрнуто.</summary>
    public static RenderedAnswer Render(string text, IReadOnlyList<ContextNorm> norms, IReadOnlyList<CheckedCitation> citations,
        string lang, string uncheckedLabel, string newTabHint)
    {
        var cited = citations.Where(c => c.Kind == CitationKind.Shown).Select(c => (c.LawSlug, c.Segment)).Distinct()
            .Select(c => norms.FirstOrDefault(n => n.LawSlug == c.LawSlug && n.Segment == c.Segment))
            .OfType<ContextNorm>().ToList();
        return new RenderedAnswer(AnswerParser.Split(text), new AnswerHtml(citations, lang, uncheckedLabel, newTabHint),
            cited, norms.Except(cited).ToList());
    }

    public static RenderedAnswer Render(CaseEntry entry, string lang, string uncheckedLabel, string newTabHint) =>
        Render(entry.AnswerText,
            JsonSerializer.Deserialize<List<ContextNorm>>(entry.NormsJson, Json) ?? [],
            JsonSerializer.Deserialize<List<CheckedCitation>>(entry.CitationsJson, Json) ?? [],
            lang, uncheckedLabel, newTabHint);

    /// <summary>Прошлые вопросы и выводы — для уточнения (модели — только чтобы понять вопрос).</summary>
    public static CaseHistory History(ConsultationCase item) =>
        new(item.Entries.OrderBy(e => e.Position)
            .Select(e => (e.Question, Short(e)))
            .ToList());

    private static string Short(CaseEntry e)
    {
        if (e.Status != nameof(ConsultationStatus.Answer)) return "(no answer on the basis of the provisions)";
        var result = AnswerParser.Split(e.AnswerText).Result;
        return result.Length <= ShortAnswerChars ? result : result[..ShortAnswerChars].TrimEnd() + " …";
    }
}
