using System.Text.Json;
using System.Text.Json.Serialization;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Topics;

/// <summary>Текст на двух языках тем (ru, de) и нормы, на которых он основан: "bgb 558b 1" — закон, норма, абзац.</summary>
public sealed record TopicText(
    [property: JsonPropertyName("ru")] string Ru,
    [property: JsonPropertyName("de")] string De,
    [property: JsonPropertyName("norms")] IReadOnlyList<string>? Norms = null)
{
    /// <summary>Текст на языке страницы: русский — для ru, для остальных — немецкий (темы пока только на ru и de).</summary>
    public string For(string lang) => lang == "ru" ? Ru : De;
    public IReadOnlyList<string> Refs => Norms ?? [];
}

/// <summary>Организация в «Где получить помощь»: название (как пишут в Германии) и что она делает.</summary>
public sealed record TopicHelp(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("ru")] string Ru,
    [property: JsonPropertyName("de")] string De,
    [property: JsonPropertyName("norms")] IReadOnlyList<string>? Norms = null)
{
    public string For(string lang) => lang == "ru" ? Ru : De;
    public IReadOnlyList<string> Refs => Norms ?? [];
}

/// <summary>
/// Тема (пункт 4.4 задания по дизайну, решение владельца 03.11.2026): о чём тема, важные сроки, главное (4–7 пунктов,
/// норма мелко в конце), типичные вопросы (строки интерфейса Topic_{Key}_Q1–3), где получить помощь.
/// </summary>
public sealed record Topic(
    [property: JsonPropertyName("slug")] string Slug,
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("area")] LegalArea Area,
    [property: JsonPropertyName("title")] TopicText Title,
    [property: JsonPropertyName("lead")] TopicText Lead,
    [property: JsonPropertyName("alert")] TopicText? Alert,
    [property: JsonPropertyName("deadlines")] IReadOnlyList<TopicText> Deadlines,
    [property: JsonPropertyName("points")] IReadOnlyList<TopicText> Points,
    [property: JsonPropertyName("stepwise")] bool Stepwise,
    [property: JsonPropertyName("help")] IReadOnlyList<TopicHelp> Help)
{
    /// <summary>Все нормы темы — для проверки после импорта.</summary>
    public IEnumerable<string> AllRefs =>
        new[] { Lead, Alert }.OfType<TopicText>().Concat(Deadlines).Concat(Points).SelectMany(t => t.Refs)
            .Concat(Help.SelectMany(h => h.Refs)).Distinct();
}

/// <summary>Ссылка на норму из текста темы: "bgb 558b 1" → закон bgb, норма 558b, абзац 1.</summary>
public sealed record TopicNormRef(string LawSlug, string Number, string? Subsection)
{
    public static TopicNormRef Parse(string value)
    {
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return new TopicNormRef(parts[0], parts[1], parts.Length > 2 ? parts[2] : null);
    }
}

/// <summary>
/// Темы из файла Topics/topics.json (в сборке). Тексты — черновики владельца и Claude Code, каждое утверждение сверено
/// с текстом нормы в базе на дату <see cref="CheckedOn"/>; перед публикацией их проверяет юрист (Q8).
/// </summary>
public sealed class TopicCatalog
{
    private sealed record File(
        [property: JsonPropertyName("checkedOn")] DateOnly CheckedOn,
        [property: JsonPropertyName("topics")] IReadOnlyList<Topic> Topics);

    public DateOnly CheckedOn { get; }
    public IReadOnlyList<Topic> Topics { get; }

    public TopicCatalog()
    {
        using var stream = typeof(TopicCatalog).Assembly.GetManifestResourceStream("GesetzPortal.Infrastructure.Topics.topics.json")
            ?? throw new InvalidOperationException("Нет Topics/topics.json в сборке Infrastructure.");
        var file = JsonSerializer.Deserialize<File>(stream, new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter() },
            ReadCommentHandling = JsonCommentHandling.Skip,
        }) ?? throw new InvalidOperationException("Пустой topics.json.");
        CheckedOn = file.CheckedOn;
        Topics = file.Topics;
    }

    public Topic? Find(string slug) => Topics.FirstOrDefault(t => t.Slug == slug);

    /// <summary>Нормы строки о Beratungshilfe, которая стоит во всех темах («Где получить помощь»).</summary>
    public static readonly IReadOnlyList<string> BeratungshilfeRefs = ["berhg 1 1", "berhg 4 1", "berhg 6 1", "berhg 6 2"];
}

/// <summary>Норма из текста темы, найденная в базе: подпись («§ 558b Abs. 1 BGB»), адрес, изменилась ли после сверки.</summary>
public sealed record TopicNorm(TopicNormRef Ref, string Label, string LawSlug, string Segment, DateOnly ValidFrom);

/// <summary>
/// Нормы тем в базе (решение владельца 03.11.2026, пункт 3): у каждой нормы — дата текущей редакции. Если редакция
/// новее даты сверки тем или нормы больше нет — тема «нужна проверка» (страница темы и журнал импортёра).
/// </summary>
public sealed class TopicNorms(GesetzPortalDbContext db, TopicCatalog catalog)
{
    public async Task<IReadOnlyDictionary<string, TopicNorm>> ResolveAsync(IEnumerable<string> refs, CancellationToken ct)
    {
        var parsed = refs.Distinct().ToDictionary(r => r, TopicNormRef.Parse);
        var slugs = parsed.Values.Select(r => r.LawSlug).Distinct().ToList();
        var numbers = parsed.Values.Select(r => r.Number).Distinct().ToList();
        var rows = await db.Norms.AsNoTracking()
            .Where(n => slugs.Contains(n.Law.Slug) && n.Number != null && numbers.Contains(n.Number))
            .Select(n => new
            {
                n.Law.Slug, n.Number, n.Designation, n.Law.Abbreviation, n.Law.OfficialAbbreviation,
                ValidFrom = n.Versions.Where(v => v.ValidTo == null).Select(v => v.ValidFrom).FirstOrDefault(),
            })
            .ToListAsync(ct);
        var result = new Dictionary<string, TopicNorm>();
        foreach (var (key, r) in parsed)
        {
            var row = rows.FirstOrDefault(x => x.Slug == r.LawSlug && x.Number == r.Number);
            if (row is null) continue;
            var abbreviation = LawNames.DisplayAbbreviation(row.OfficialAbbreviation, row.Abbreviation);
            var label = r.Subsection is { } abs ? $"{row.Designation} Abs. {abs} {abbreviation}" : $"{row.Designation} {abbreviation}";
            result[key] = new TopicNorm(r, label, r.LawSlug, r.Number, row.ValidFrom);
        }
        return result;
    }

    /// <summary>Что в теме требует проверки: нормы с редакцией новее даты сверки и не найденные нормы.</summary>
    public async Task<IReadOnlyList<string>> NeedsReviewAsync(Topic topic, CancellationToken ct)
    {
        var refs = topic.AllRefs.Concat(TopicCatalog.BeratungshilfeRefs).Distinct().ToList();
        var found = await ResolveAsync(refs, ct);
        return refs.Select(r => found.TryGetValue(r, out var n)
                ? n.ValidFrom > catalog.CheckedOn ? $"{n.Label}: новая редакция с {n.ValidFrom:dd.MM.yyyy}" : null
                : $"{r}: нормы нет в базе")
            .OfType<string>().ToList();
    }
}
