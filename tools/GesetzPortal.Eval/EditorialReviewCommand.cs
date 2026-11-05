using GesetzPortal.Infrastructure.Editorial;

/// <summary>
/// Отметить тексты как проверенные редакцией (D42): отпечатки считаются по текущим текстам, запись — в
/// <c>src/GesetzPortal.Infrastructure/Editorial/editorial-reviews.json</c>. Базы не нужно. То же делает кнопка «Проверено»
/// на странице редакционной проверки (D46).
///   dotnet run --project tools/GesetzPortal.Eval -- editorial-review &lt;topic|test|glossary|letter&gt; &lt;язык&gt; &lt;ГГГГ-ММ-ДД&gt; &lt;id,id,…|all&gt; [примечание]
/// Только для текстов, которые владелец действительно прочитал в нынешнем виде.
/// </summary>
internal static class EditorialReviewCommand
{
    public static int Run(string kind, string lang, string date, string ids, string? note)
    {
        var texts = EditorialTexts.Of(kind, lang).ToDictionary(t => t.Id);
        var wanted = ids == "all" ? texts.Keys.ToList() : ids.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        var unknown = wanted.Where(id => !texts.ContainsKey(id)).ToList();
        if (unknown.Count > 0)
        {
            Console.WriteLine($"Нет таких текстов ({kind}, {lang}): {string.Join(", ", unknown)}");
            return 1;
        }
        var root = EditorialStore.FindRepositoryRoot(Directory.GetCurrentDirectory())
            ?? throw new InvalidOperationException("Запускать из папки репозитория");
        var store = new EditorialStore(root);
        foreach (var id in wanted) store.MarkReviewed(texts[id], DateOnly.Parse(date), note);
        Console.WriteLine($"Отмечено проверенными: {wanted.Count} ({kind}, {lang}, {date}). Всего записей: {store.Reviews().All.Count} → {store.RegistryPath}");
        return 0;
    }
}
