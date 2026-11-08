using System.Text.RegularExpressions;

namespace GesetzPortal.Ai.Consultation;

/// <summary>
/// Стиль ответа — безлично, как справка (замечание владельца 09.11.2026): не «Я понял ваш вопрос так», а «Вопрос понят
/// так: …»; без «я» в ответе. Инструкция модели — правила 4 и 7 (<see cref="ConsultationPrompt"/>); здесь —
/// автоматическая проверка (журнал, проба консультации) и замена старой формулы «Я понял…» в строке UNDERSTOOD.
/// </summary>
public static partial class AnswerStyle
{
    /// <summary>Безличное начало строки «как понят вопрос» по языку.</summary>
    public static readonly IReadOnlyDictionary<string, string> UnderstoodPrefix = new Dictionary<string, string>
    {
        ["ru"] = "Вопрос понят так:",
        ["uk"] = "Питання зрозуміле так:",
        ["de"] = "Die Frage wurde so verstanden:",
        ["en"] = "The question is understood as:",
        ["tr"] = "Soru şöyle anlaşıldı:",
        ["pl"] = "Pytanie zrozumiano tak:",
        ["ro"] = "Întrebarea a fost înțeleasă astfel:",
        ["hr"] = "Pitanje je shvaćeno ovako:",
        ["it"] = "La domanda è stata intesa così:",
        ["es"] = "La pregunta se ha entendido así:",
        ["fr"] = "La question a été comprise ainsi :",
        ["pt"] = "A pergunta foi entendida assim:",
    };

    /// <summary>
    /// «Я понял ваш вопрос так: …» → «Вопрос понят так: …» (и на других языках). Меняется только формула до двоеточия;
    /// без двоеточия текст остаётся как есть — его отметит <see cref="FirstPerson"/>.
    /// </summary>
    public static string ImpersonalUnderstood(string text)
    {
        var m = FirstPersonUnderstoodRegex().Match(text);
        if (!m.Success) return text;
        var lang = m.Groups["ru"].Success ? "ru" : m.Groups["uk"].Success ? "uk" : m.Groups["de"].Success ? "de"
            : m.Groups["en"].Success ? "en" : m.Groups["tr"].Success ? "tr" : m.Groups["pl"].Success ? "pl"
            : m.Groups["ro"].Success ? "ro" : m.Groups["hr"].Success ? "hr" : m.Groups["it"].Success ? "it"
            : m.Groups["es"].Success ? "es" : m.Groups["fr"].Success ? "fr" : "pt";
        return UnderstoodPrefix[lang] + " " + text[m.Length..].TrimStart();
    }

    /// <summary>Слова от первого лица в ответе («я», «ich», «I», «мне» …) — для проверки стиля; пусто — стиль безличный.</summary>
    public static IReadOnlyList<string> FirstPerson(string text) =>
        [.. FirstPersonRegex().Matches(text).Select(m => m.Value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)];

    // Формула до двоеточия (не дальше 80 знаков): «Я понял ваш вопрос так:», «Ich habe Ihre Frage so verstanden:» …
    [GeneratedRegex(@"^\s*(?:(?<ru>Я\s+понял[аи]?)|(?<uk>Я\s+зрозумі(?:в|ла))|(?<de>Ich\s+(?:habe|verstehe))|(?<en>I\s+(?:have\s+)?underst(?:ood|and))|(?<tr>Sorunuzu)|(?<pl>Zrozumia(?:łem|łam))|(?<ro>Am\s+înțeles)|(?<hr>Razumio\s+sam|Razumjela\s+sam)|(?<it>Ho\s+capito)|(?<es>He\s+entendido|Entendí)|(?<fr>J['’]ai\s+compris)|(?<pt>Entendi))[^:\n]{0,80}:", RegexOptions.IgnoreCase)]
    private static partial Regex FirstPersonUnderstoodRegex();

    // Первое лицо единственного числа на языках сайта (без учёта регистра). Не берутся: «ja» (по-немецки «да»), «EU»
    // (Евросоюз; португальское «eu» — только строчными). «I» — с учётом регистра и не после «BGBl.», «Teil», «Buch», «SGB»,
    // «Art.» (там это римская цифра)
    [GeneratedRegex(@"(?<![\p{L}])(?:(?i:я|мне|меня|мной|мною|мені|мене|ich|mich|mir|mnie|ben|bence|io|yo|je|j['’]|my|me)|eu)(?![\p{L}])|(?<!(?:BGBl\.|Teil|Buch|SGB|Art\.|Abschnitt|Kapitel|\d)\s)(?<![\p{L}])I(?![\p{L}.])(?!\s(?:S\.|Nr\.|\d))", RegexOptions.CultureInvariant)]
    private static partial Regex FirstPersonRegex();
}
