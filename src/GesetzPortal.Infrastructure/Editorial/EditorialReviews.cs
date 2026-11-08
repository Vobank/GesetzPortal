using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GesetzPortal.Core.Learning;
using GesetzPortal.Infrastructure.Letters;
using GesetzPortal.Infrastructure.Topics;

namespace GesetzPortal.Infrastructure.Editorial;

/// <summary>Виды текстов, подготовленных с помощью ИИ (пометка по Art. 50 Abs. 4 AI Act, D42).</summary>
public static class AiContentKind
{
    public const string Topic = "topic";
    public const string TestExplanation = "test";
    public const string Glossary = "glossary";
    public const string Letter = "letter";

    public static readonly IReadOnlyList<string> All = [Topic, TestExplanation, Glossary, Letter];
}

/// <summary>
/// Запись о проверке редакцией (владельцем): вид текста, его адрес (тема, вопрос, термин, письмо), язык, отпечаток
/// проверенного текста и дата. Отпечаток не совпал — текст изменился после проверки, считается непроверенным.
/// </summary>
public sealed record EditorialReview(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("lang")] string Lang,
    [property: JsonPropertyName("hash")] string Hash,
    [property: JsonPropertyName("date")] DateOnly Date,
    [property: JsonPropertyName("note")] string? Note = null);

public sealed record EditorialReviewFile(
    [property: JsonPropertyName("reviews")] IReadOnlyList<EditorialReview> Reviews);

/// <summary>
/// Реестр проверок редакцией (D42, 05.11.2026): файл <c>Editorial/editorial-reviews.json</c>, встроен в сборку. Каждый
/// текст, подготовленный с помощью ИИ, показывается с пометкой «Подготовлено с помощью ИИ»; если в реестре есть его
/// проверка с тем же отпечатком — «…, проверено редакцией &lt;дата&gt;». Отметить проверку — команда
/// <c>editorial-review</c> в tools/GesetzPortal.Eval (отпечатки считаются по текущим текстам).
/// </summary>
public sealed class EditorialReviews
{
    private static readonly Lazy<EditorialReviews> Embedded = new(() => Parse(ReadEmbedded()));
    private readonly Dictionary<(string Kind, string Id, string Lang), EditorialReview> _byKey;

    public EditorialReviews(IEnumerable<EditorialReview> reviews) =>
        _byKey = reviews.GroupBy(r => (r.Kind, r.Id, r.Lang)).ToDictionary(g => g.Key, g => g.MaxBy(r => r.Date)!);

    public IReadOnlyCollection<EditorialReview> All => _byKey.Values;

    public static EditorialReviews Load() => Embedded.Value;

    public static EditorialReviews Parse(string json) =>
        new(JsonSerializer.Deserialize<EditorialReviewFile>(json, new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip })!.Reviews);

    /// <summary>Дата проверки редакцией именно этого текста; null — не проверен или изменился после проверки.</summary>
    public DateOnly? ReviewedOn(string kind, string id, string lang, IEnumerable<string?> parts) =>
        _byKey.TryGetValue((kind, id, lang), out var r) && r.Hash == Hash(parts) ? r.Date : null;

    public EditorialReview? Find(string kind, string id, string lang) => _byKey.GetValueOrDefault((kind, id, lang));

    /// <summary>Без отметок у этих текстов (все языки): цифру в тексте надо проверить после изменения закона (D69).</summary>
    public EditorialReviews Without(IReadOnlySet<(string Kind, string Id)> texts) =>
        new(_byKey.Values.Where(r => !texts.Contains((r.Kind, r.Id))));

    /// <summary>Отпечаток текста: SHA-256 частей (пробелы по краям не важны), первые 16 знаков.</summary>
    public static string Hash(IEnumerable<string?> parts)
    {
        var text = string.Join('\u001f', parts.Select(p => (p ?? "").Trim().Normalize(NormalizationForm.FormC)));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
    }

    private static string ReadEmbedded()
    {
        using var stream = typeof(EditorialReviews).Assembly.GetManifestResourceStream("GesetzPortal.Infrastructure.Editorial.editorial-reviews.json")
            ?? throw new InvalidOperationException("Не найден встроенный файл Editorial/editorial-reviews.json");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

/// <summary>
/// Что именно проверяет редакция — те части текста, которые видит читатель. Язык текста: темы, объяснения теста и письма
/// пока только ru и de (на других языках страницы — немецкий текст), глоссарий — перевод на язык страницы и немецкое определение.
/// </summary>
public static class AiContentParts
{
    public static string TextLang(string pageLang) => pageLang == "ru" ? "ru" : "de";

    public static IEnumerable<string?> Topic(Topic t, string lang)
    {
        lang = TextLang(lang);
        yield return t.Title.For(lang);
        yield return t.Lead.For(lang);
        yield return t.Alert?.For(lang);
        foreach (var d in t.Deadlines) yield return d.For(lang);
        foreach (var p in t.Points) yield return p.For(lang);
        foreach (var h in t.Help) { yield return h.Name; yield return h.For(lang); }
    }

    public static IEnumerable<string?> Explanation(TestQuestion q, string lang)
    {
        yield return q.Explanation?.For(TextLang(lang));
    }

    public static IEnumerable<string?> Glossary(string term, string? translation, string? note, string? definition) =>
        [term, translation, note, definition];

    public static IEnumerable<string?> Letter(Letter l, string lang)
    {
        lang = TextLang(lang);
        yield return l.Sender.For(lang);
        yield return l.Title.For(lang);
        yield return l.Short.For(lang);
        foreach (var t in l.Recognize) yield return t.For(lang);
        foreach (var p in l.Sample) { yield return p.Part.For(lang); yield return p.Text; yield return p.Note.For(lang); }
        foreach (var t in l.Deadlines) yield return t.For(lang);
        foreach (var t in l.Actions) yield return t.For(lang);
    }
}
