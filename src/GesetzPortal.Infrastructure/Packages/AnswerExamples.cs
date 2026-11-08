using System.Text.Json;

namespace GesetzPortal.Infrastructure.Packages;

/// <summary>Норма, на которую ссылается пример ответа: «§ 536 BGB» → /{язык}/gesetze/bgb/536.</summary>
public sealed record ExampleNorm(string Citation, string Law, string Segment);

/// <summary>
/// Пример настоящего ответа консультации для страницы пакетов (задание владельца 08.11.2026, п. 5). Текст — без правок,
/// как его вернула модель (без строки STATUS), из платного прогона эталонных вопросов.
/// </summary>
public sealed record AnswerExample(string Id, string Source, string Model, DateOnly Date, string Question, string Answer,
    IReadOnlyList<ExampleNorm> Norms);

/// <summary>Примеры из Packages/answer-examples.json: ru — свой, остальные языки — немецкий.</summary>
public sealed class AnswerExamples(IReadOnlyDictionary<string, AnswerExample> byLanguage)
{
    public AnswerExample For(string lang) => byLanguage.TryGetValue(lang, out var e) ? e : byLanguage["de"];

    public IEnumerable<KeyValuePair<string, AnswerExample>> All => byLanguage;

    public static AnswerExamples Load()
    {
        using var stream = typeof(AnswerExamples).Assembly.GetManifestResourceStream("GesetzPortal.Infrastructure.Packages.answer-examples.json")
            ?? throw new InvalidOperationException("Нет Packages/answer-examples.json в сборке Infrastructure.");
        var map = JsonSerializer.Deserialize<Dictionary<string, AnswerExample>>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
        }) ?? throw new InvalidOperationException("Пустой answer-examples.json.");
        if (!map.ContainsKey("de")) throw new InvalidOperationException("В answer-examples.json нет немецкого примера.");
        return new AnswerExamples(map);
    }
}
