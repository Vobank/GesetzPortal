using System.Text.Json;
using System.Text.Json.Serialization;

namespace GesetzPortal.Infrastructure.Letters;

/// <summary>Текст на de и ru (как темы) и нормы, на которых он основан: «bgb 558b 2» — закон, норма, абзац.</summary>
public sealed record LetterText(
    [property: JsonPropertyName("de")] string De,
    [property: JsonPropertyName("ru")] string Ru,
    [property: JsonPropertyName("refs")] IReadOnlyList<string>? Refs = null)
{
    public string For(string lang) => lang == "ru" ? Ru : De;
}

/// <summary>Часть образца письма: название части, выдуманный текст «Muster» по-немецки и объяснение с нормами.</summary>
public sealed record LetterPart(
    [property: JsonPropertyName("part")] LetterText Part,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("note")] LetterText Note);

/// <summary>
/// Вид письма из словаря писем (E8): «Коротко» (что это и главный срок, E13), как узнать, образец по частям, сроки, что можно сделать, где помощь, слова из
/// глоссария. Каждое утверждение — со ссылкой на норму из базы (решение владельца 05.11.2026).
/// </summary>
public sealed record Letter(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("group")] LetterText Group,
    [property: JsonPropertyName("sender")] LetterText Sender,
    [property: JsonPropertyName("title")] LetterText Title,
    [property: JsonPropertyName("short")] LetterText Short,
    [property: JsonPropertyName("recognize")] IReadOnlyList<LetterText> Recognize,
    [property: JsonPropertyName("sample")] IReadOnlyList<LetterPart> Sample,
    [property: JsonPropertyName("deadlines")] IReadOnlyList<LetterText> Deadlines,
    [property: JsonPropertyName("actions")] IReadOnlyList<LetterText> Actions,
    [property: JsonPropertyName("help")] IReadOnlyList<string> Help,
    [property: JsonPropertyName("terms")] IReadOnlyList<string> Terms)
{
    /// <summary>Все утверждения письма (без самих выдуманных образцов): у каждого должна быть норма.</summary>
    public IEnumerable<LetterText> Statements =>
        new[] { Short }.Concat(Recognize).Concat(Sample.Select(p => p.Note)).Concat(Deadlines).Concat(Actions);
}

public sealed record LetterCatalogData(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("checkedOn")] DateOnly CheckedOn,
    [property: JsonPropertyName("letters")] IReadOnlyList<Letter> Letters);

/// <summary>
/// Словарь писем (E8): файл <c>Letters/letters.json</c>, встроен в сборку. <b>Черновик</b> — на сайте не показывается,
/// пока не проверит юрист (решение владельца 05.11.2026); страницы появятся отдельным шагом плана.
/// </summary>
public static class LetterCatalog
{
    private static readonly Lazy<LetterCatalogData> Embedded = new(() =>
    {
        var assembly = typeof(LetterCatalog).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("letters.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name)!;
        return JsonSerializer.Deserialize<LetterCatalogData>(stream) ?? throw new InvalidDataException("Словарь писем пуст.");
    });

    public static LetterCatalogData Load() => Embedded.Value;
}
