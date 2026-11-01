using System.Text.RegularExpressions;
using GesetzPortal.Core.Localization;

namespace GesetzPortal.Ai.Consultation;

/// <summary>
/// Грубое определение языка вопроса и ответа для 12 языков сайта (правило 3 инструкций: отвечать на языке
/// вопроса). Кириллица различается по буквам (і ї є ґ — украинский, ы э ъ ё — русский), латиница — по частым
/// служебным словам и особым буквам. В ответе не учитываются немецкие цитаты в кавычках, текст в скобках
/// (там немецкие термины), строка статуса и строка «Normen:». null — определить не удалось.
/// </summary>
public static partial class AnswerLanguage
{
    private static readonly Dictionary<string, string[]> Words = new()
    {
        ["de"] = ["der", "die", "das", "und", "ist", "nicht", "nach", "wenn", "mit", "eine", "ein", "zu", "den", "dem", "des", "auf",
            "für", "sich", "oder", "werden", "wird", "wer", "wie", "was", "wann", "darf", "ich", "kann", "muss", "bei", "von", "mein", "meine"],
        ["en"] = ["the", "and", "is", "of", "to", "if", "not", "in", "for", "be", "under", "this", "with", "are", "or", "what", "who",
            "how", "can", "my", "does", "do", "i", "an", "it", "that", "which", "only"],
        ["tr"] = ["ve", "bir", "bu", "için", "ile", "olarak", "veya", "göre", "değil", "olan", "ise", "kadar", "nedir", "mı", "mi",
            "mu", "mü", "nasıl", "ne", "kaç", "var", "yok", "beni", "eşimin"],
        ["pl"] = ["i", "w", "nie", "jest", "na", "się", "z", "do", "że", "to", "jak", "czy", "co", "jakie", "kto", "może", "lub"],
        ["ro"] = ["și", "în", "nu", "este", "la", "cu", "pe", "pentru", "care", "sau", "ce", "cum", "cine", "poate", "un", "o"],
        ["it"] = ["il", "di", "che", "e", "non", "è", "per", "un", "una", "con", "del", "della", "come", "chi", "può", "gli"],
        ["es"] = ["el", "de", "que", "y", "no", "es", "en", "por", "un", "una", "con", "los", "las", "para", "cómo", "quién", "puede"],
        ["fr"] = ["le", "de", "et", "les", "des", "est", "pas", "en", "un", "une", "pour", "que", "qui", "dans", "comment", "peut", "du"],
        ["pt"] = ["o", "de", "que", "e", "não", "é", "em", "um", "uma", "para", "com", "os", "como", "quem", "pode", "do", "da"],
        ["hr"] = ["i", "je", "u", "na", "se", "da", "ne", "za", "od", "što", "kako", "tko", "može", "li", "ili"],
    };

    // Буквы, которые выдают язык (вес выше, чем у служебного слова)
    private static readonly Dictionary<string, string> Letters = new()
    {
        ["de"] = "äß",
        ["tr"] = "şğı",
        ["pl"] = "ąęłśźżń",
        ["ro"] = "ășțţş",
        ["es"] = "ñ¿¡",
        ["pt"] = "ãõ",
        ["fr"] = "èêœë",
        ["hr"] = "čćđšž",
    };

    /// <summary>Язык вопроса: вопросы короткие, поэтому порог ниже.</summary>
    public static string? DetectQuestion(string question) => Detect(question, minScore: 2);

    /// <summary>Язык ответа модели (без немецких цитат, скобок, строки статуса и «Normen:»).</summary>
    public static string? DetectAnswer(string answer) => Detect(StripQuoted(answer), minScore: 5);

    /// <summary>Ответ определённо не на ожидаемом языке. Если язык не определён — не считается ошибкой.</summary>
    public static bool IsWrong(string answer, string? expected)
    {
        if (expected is null) return false;
        var detected = DetectAnswer(answer);
        if (detected is not null && !string.Equals(detected, expected, StringComparison.OrdinalIgnoreCase)) return true;

        // Смешанный ответ: первая фраза на языке вопроса, объяснение — на другом. Проверяется каждый
        // заметный абзац (от 12 слов без цитат) отдельно.
        return ParagraphRegex().Split(StripQuoted(answer))
            .Where(p => WordRegex().Count(p) >= 12)
            .Select(p => Detect(p, minScore: 4, cyrillicWithoutMarksIsRussian: false))
            .Any(lang => lang is not null && !string.Equals(lang, expected, StringComparison.OrdinalIgnoreCase));
    }

    /// <param name="cyrillicWithoutMarksIsRussian">Кириллица без і/ї/є/ґ и без ы/э/ъ/ё — русский (для вопросов)
    /// или «не определён» (для отдельных абзацев ответа, где короткий украинский абзац может обойтись без «і»).</param>
    public static string? Detect(string text, int minScore, bool cyrillicWithoutMarksIsRussian = true)
    {
        var lower = text.ToLowerInvariant();

        var ukLetters = lower.Count(c => c is 'і' or 'ї' or 'є' or 'ґ');
        var ruLetters = lower.Count(c => c is 'ы' or 'э' or 'ъ' or 'ё');
        var cyrillic = lower.Count(c => c is >= 'а' and <= 'я') + ukLetters + ruLetters;
        var latin = lower.Count(char.IsAsciiLetterLower);
        // В украинском почти в каждой фразе есть «і», в русском этой буквы нет
        if (cyrillic > latin)
            return ukLetters == 0 && ruLetters == 0 ? (cyrillicWithoutMarksIsRussian ? "ru" : null)
                : ukLetters == 0 ? "ru" : ruLetters == 0 ? "uk" : ukLetters > ruLetters ? "uk" : "ru";

        var words = WordRegex().Matches(lower).Select(m => m.Value).ToList();
        var scores = Words.ToDictionary(kv => kv.Key, kv => words.Count(w => kv.Value.Contains(w)));
        foreach (var (lang, letters) in Letters)
            scores[lang] += 3 * lower.Count(letters.Contains);

        var ranked = scores.OrderByDescending(kv => kv.Value).ToList();
        var (best, second) = (ranked[0], ranked[1]);
        // Нужен явный перевес: служебные слова («de», «e», «i») общие у нескольких языков
        return best.Value >= minScore && best.Value > second.Value * 1.3 ? best.Key : null;
    }

    /// <summary>Напоминание модели при повторном запросе: ответить целиком на языке вопроса.</summary>
    public static string Reminder(string languageCode)
    {
        var name = SupportedLanguages.TryGet(languageCode, out var language) ? language.EnglishName : languageCode;
        return $"""

            IMPORTANT: The question above is written in {name}. Your previous reply was not in {name}.
            Write your entire reply in {name}: keep the STATUS line and the "Normen:" line as they are,
            quote the law in German, but write all explanations in {name}.
            """;
    }

    private static string StripQuoted(string text) => QuotedRegex().Replace(text, " ");

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex WordRegex();

    // Абзац: пустая строка или новый пункт списка / заголовок
    [GeneratedRegex(@"\r?\n\s*\r?\n|\r?\n(?=\s*(?:[-*•]|\d+\.|\*\*))")]
    private static partial Regex ParagraphRegex();

    [GeneratedRegex(@"„[^“”""]*[“”""]|""[^""\n]*""|«[^»]*»|‚[^‘’]*[‘’]|\([^)]*\)|^\W*STATUS:.*$|^\W*Norm(en)?:.*$|^\W*Норми?:.*$",
        RegexOptions.Multiline)]
    private static partial Regex QuotedRegex();
}
