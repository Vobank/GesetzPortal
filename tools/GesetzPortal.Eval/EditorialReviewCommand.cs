using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using GesetzPortal.Infrastructure.Editorial;
using GesetzPortal.Infrastructure.Glossary;
using GesetzPortal.Infrastructure.Learning;
using GesetzPortal.Infrastructure.Letters;
using GesetzPortal.Infrastructure.Topics;

/// <summary>
/// Отметить тексты как проверенные редакцией (D42): отпечатки считаются по текущим текстам, запись — в
/// <c>src/GesetzPortal.Infrastructure/Editorial/editorial-reviews.json</c>. Базы не нужно.
///   dotnet run --project tools/GesetzPortal.Eval -- editorial-review &lt;topic|test|glossary|letter&gt; &lt;язык&gt; &lt;ГГГГ-ММ-ДД&gt; &lt;id,id,…|all&gt; [примечание]
/// Только для текстов, которые владелец действительно прочитал в нынешнем виде.
/// </summary>
internal static class EditorialReviewCommand
{
    public static int Run(string kind, string lang, string date, string ids, string? note)
    {
        var texts = Texts(kind, lang);
        var wanted = ids == "all" ? texts.Keys.ToList() : ids.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        var unknown = wanted.Where(id => !texts.ContainsKey(id)).ToList();
        if (unknown.Count > 0)
        {
            Console.WriteLine($"Нет таких текстов ({kind}, {lang}): {string.Join(", ", unknown)}");
            return 1;
        }
        var path = FilePath();
        var lines = File.ReadAllLines(path);
        var header = lines.TakeWhile(l => l.StartsWith("//")).ToList();
        var current = EditorialReviews.Parse(File.ReadAllText(path)).All
            .Where(r => !(r.Kind == kind && r.Lang == lang && wanted.Contains(r.Id))).ToList();
        current.AddRange(wanted.Select(id => new EditorialReview(kind, id, lang, EditorialReviews.Hash(texts[id]), DateOnly.Parse(date), note)));
        var ordered = current.OrderBy(r => r.Kind, StringComparer.Ordinal).ThenBy(r => r.Lang, StringComparer.Ordinal)
            .ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
        var body = JsonSerializer.Serialize(new EditorialReviewFile(ordered), new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        });
        File.WriteAllText(path, string.Join('\n', header) + '\n' + body + '\n');
        Console.WriteLine($"Отмечено проверенными: {wanted.Count} ({kind}, {lang}, {date}). Всего записей: {ordered.Count} → {path}");
        return 0;
    }

    /// <summary>Тексты вида на языке: адрес → части, как их видит читатель (те же, что считает сайт).</summary>
    public static Dictionary<string, IReadOnlyList<string?>> Texts(string kind, string lang) => kind switch
    {
        AiContentKind.Topic => new TopicCatalog().Topics.ToDictionary(t => t.Slug, t => (IReadOnlyList<string?>)[.. AiContentParts.Topic(t, lang)]),
        AiContentKind.TestExplanation => EinbuergerungstestCatalog.Load().Questions.Where(q => q.Explanation is not null)
            .ToDictionary(q => q.Id, q => (IReadOnlyList<string?>)[.. AiContentParts.Explanation(q, lang)]),
        AiContentKind.Glossary => TermGlossarySync.LoadEmbedded().ToDictionary(e => e.Term, e =>
        {
            var t = e.Translations.GetValueOrDefault(lang);
            return (IReadOnlyList<string?>)[.. AiContentParts.Glossary(e.Term, t?.Text, t?.Note, e.Definition)];
        }),
        AiContentKind.Letter => LetterCatalog.Load().Letters.ToDictionary(l => l.Key, l => (IReadOnlyList<string?>)[.. AiContentParts.Letter(l, lang)]),
        _ => throw new ArgumentException($"Неизвестный вид текста «{kind}»: {string.Join(", ", AiContentKind.All)}"),
    };

    private static string FilePath()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GesetzPortal.slnx"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("Запускать из папки репозитория"),
            "src", "GesetzPortal.Infrastructure", "Editorial", "editorial-reviews.json");
    }
}
