using GesetzPortal.Ai.Consultation;
using GesetzPortal.Infrastructure.Packages;
using GesetzPortal.Web.Consultation;

namespace GesetzPortal.Web.Packages;

/// <summary>Пример ответа (answer-examples.json) → тот же безопасный HTML, что у настоящего ответа (AnswerHtml, C11).</summary>
public static class PackageExample
{
    /// <summary>Нормы примера считаются «показанными модели» — ссылки ведут на страницы норм.</summary>
    public static AnswerHtml Html(AnswerExample example, string lang, string uncheckedLabel, string newTabHint) =>
        new(example.Norms.Select(n => new CheckedCitation(n.Citation, n.Law, n.Segment, CitationKind.Shown)).ToList(),
            lang, uncheckedLabel, newTabHint);
}
