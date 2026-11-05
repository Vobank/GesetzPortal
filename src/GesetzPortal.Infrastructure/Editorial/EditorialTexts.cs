using GesetzPortal.Infrastructure.Glossary;
using GesetzPortal.Infrastructure.Learning;
using GesetzPortal.Infrastructure.Letters;
using GesetzPortal.Infrastructure.Topics;

namespace GesetzPortal.Infrastructure.Editorial;

/// <summary>Строка текста для редакционной проверки: подпись части («Объяснение», «Вариант 2») и сам текст.</summary>
public sealed record EditorialLine(string Label, string Text, string? Lang = null);

/// <summary>
/// Текст, подготовленный с помощью ИИ, для проверки владельцем (D46): вид (topic, test, glossary, letter), адрес, язык,
/// название для списка, строки для чтения, части для отпечатка (те же, что считает сайт, <see cref="AiContentParts"/>) и
/// адрес на сайте.
/// </summary>
public sealed record EditorialText(
    string Kind, string Id, string Lang, string Title, IReadOnlyList<EditorialLine> Lines, IReadOnlyList<string?> Parts, string PublicPath)
{
    public string Hash => EditorialReviews.Hash(Parts);
}

/// <summary>Все тексты ИИ на ru и de — для страницы редакционной проверки и команды <c>editorial-review</c>.</summary>
public static class EditorialTexts
{
    public static readonly IReadOnlyList<string> Languages = ["ru", "de"];

    public static IReadOnlyList<EditorialText> All() =>
        [.. Languages.SelectMany(lang => Letters(lang).Concat(Tests(lang)).Concat(Glossary(lang)).Concat(Topics(lang)))];

    public static IEnumerable<EditorialText> Of(string kind, string lang) => kind switch
    {
        AiContentKind.Letter => Letters(lang),
        AiContentKind.TestExplanation => Tests(lang),
        AiContentKind.Glossary => Glossary(lang),
        AiContentKind.Topic => Topics(lang),
        _ => throw new ArgumentException($"Неизвестный вид текста «{kind}»: {string.Join(", ", AiContentKind.All)}"),
    };

    public static EditorialText? Find(string kind, string id, string lang) =>
        AiContentKind.All.Contains(kind) ? Of(kind, lang).FirstOrDefault(t => t.Id == id) : null;

    private static IEnumerable<EditorialText> Letters(string lang) => LetterCatalog.Load().Letters.Select(l =>
    {
        var lines = new List<EditorialLine>
        {
            new("Отправитель", l.Sender.For(lang)), new("Название", l.Title.For(lang)), new("Коротко", l.Short.For(lang)),
        };
        lines.AddRange(l.Recognize.Select(t => new EditorialLine("Как узнать", t.For(lang))));
        foreach (var p in l.Sample)
        {
            lines.Add(new($"Образец — {p.Part.For(lang)}", p.Text, "de"));
            lines.Add(new("Объяснение части", p.Note.For(lang)));
        }
        lines.AddRange(l.Deadlines.Select(t => new EditorialLine("Срок", t.For(lang))));
        lines.AddRange(l.Actions.Select(t => new EditorialLine("Что можно сделать", t.For(lang))));
        return new EditorialText(AiContentKind.Letter, l.Key, lang, l.Title.For(lang), lines, [.. AiContentParts.Letter(l, lang)],
            $"/{lang}/briefe/{l.Key}");
    });

    private static IEnumerable<EditorialText> Tests(string lang) => EinbuergerungstestCatalog.Load().Questions
        .Where(q => q.Explanation is not null)
        .Select(q =>
        {
            var lines = new List<EditorialLine> { new("Вопрос", q.Question, "de") };
            lines.AddRange(q.Options.Select((o, i) => new EditorialLine(i == q.Answer ? $"Вариант {i + 1} — верный" : $"Вариант {i + 1}", o, "de")));
            lines.Add(new("Объяснение", q.Explanation!.For(lang)));
            if (q.Norms is { Count: > 0 } norms) lines.Add(new("Нормы", string.Join(", ", norms), "de"));
            return new EditorialText(AiContentKind.TestExplanation, q.Id, lang, $"{q.Id}: {q.Question}", lines,
                [.. AiContentParts.Explanation(q, lang)], $"/{lang}/lernen/einbuergerungstest/frage/{q.Id}?antwort={q.Answer}");
        });

    private static IEnumerable<EditorialText> Glossary(string lang) => TermGlossarySync.LoadEmbedded()
        .Where(e => lang == "de" || e.Translations.ContainsKey(lang))
        .Select(e =>
        {
            var t = e.Translations.GetValueOrDefault(lang);
            var lines = new List<EditorialLine> { new("Термин", e.Term, "de") };
            if (t is not null)
            {
                lines.Add(new("Перевод", t.Text));
                if (t.Note is { } note) lines.Add(new("Пояснение", note));
            }
            lines.Add(new("Определение", e.Definition, "de"));
            if (e.Norm is { } norm) lines.Add(new("Основная норма", norm, "de"));
            return new EditorialText(AiContentKind.Glossary, e.Term, lang, e.Term, lines,
                [.. AiContentParts.Glossary(e.Term, t?.Text, t?.Note, e.Definition)], $"/{lang}/glossar");
        });

    private static IEnumerable<EditorialText> Topics(string lang) => new TopicCatalog().Topics.Select(t =>
    {
        var lines = new List<EditorialLine> { new("Название", t.Title.For(lang)), new("О чём тема", t.Lead.For(lang)) };
        if (t.Alert is { } alert) lines.Add(new("Важно", alert.For(lang)));
        lines.AddRange(t.Deadlines.Select(d => new EditorialLine("Срок", d.For(lang))));
        lines.AddRange(t.Points.Select(p => new EditorialLine("Главное", p.For(lang))));
        lines.AddRange(t.Help.Select(h => new EditorialLine($"Помощь — {h.Name}", h.For(lang))));
        return new EditorialText(AiContentKind.Topic, t.Slug, lang, t.Title.For(lang), lines, [.. AiContentParts.Topic(t, lang)],
            $"/{lang}/themen/{t.Slug}");
    });
}
