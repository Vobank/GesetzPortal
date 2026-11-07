using System.Text.RegularExpressions;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>
/// Без модели (замер «потолка», вариант «в», 07.11.2026): убрать приветствия и просьбы о помощи, длинный вопрос разбить на
/// предложения — поиск идёт по каждому и результаты объединяются. Только замер: на сайте выключено (<see cref="SearchOptions.SplitQuestion"/>).
/// </summary>
public static partial class QuestionSplitter
{
    /// <summary>Части вопроса (не меньше двух) или null — делить нечего.</summary>
    public static IReadOnlyList<string>? Split(string question)
    {
        var cleaned = Clean(question);
        var parts = Sentence().Split(cleaned)
            .Select(p => Clean(p))
            .Where(p => Words().Matches(p).Count >= 3)
            .Take(4)
            .ToList();
        if (parts.Count >= 2) return parts;
        // Одна часть — но без приветствия и просьбы она короче исходного вопроса
        var plain = question.Trim().Trim(' ', ',', '.', '?', '!', ':', ';', '-', '/');
        return parts.Count == 1 && !string.Equals(parts[0], plain, StringComparison.Ordinal) ? parts : null;
    }

    /// <summary>Вопрос без приветствий и просьб о помощи.</summary>
    public static string Clean(string text)
    {
        var result = Filler().Replace(text, " ");
        result = Spaces().Replace(result, " ").Trim(' ', ',', '.', '?', '!', ':', ';', '-', '/');
        return result;
    }

    // Приветствия, «смотри», «помоги(те) пожалуйста», «у меня вопрос», «меня интересует» — ru/uk/de/en, с частыми опечатками
    [GeneratedRegex(@"(?ix)\b(
        прив(ет|е)?|здравствуй(те)?|добрый\s+(день|вечер)|смотри(те)?|слушай(те)?|
        помоги(те)?\s+(мне\s+)?(пожалуйст[ао]|пж)?(\s+с\s+(моим\s+)?вопросом)?|
        пожалуйст[ао]|подскажи(те)?|скажи(те)?|
        у\s+м[еа]н[яр]+\s+(тут\s+)?(есть\s+)?(один\s+)?вопрос(ик)?(\s+насч[её]т\s+того)?|
        (меня|мне)\s+ин[еа]?т?[еи]рес(ует|но)|ин[еа]?т?[еи]ресуюсь\s+(одним\s+)?вопросом|
        не\s+мог(ли|ла)?\s+бы\s+(ты|вы)\s+(мне\s+)?(подсказать|помочь)|
        hallo|halo|hi|hey|schau\s+mal|kannst\s+du\s+mir\s+(bitte\s+)?(damit\s+)?helfen|bitte|meine\s+frage\s+ist
    )\b")]
    private static partial Regex Filler();

    [GeneratedRegex(@"(?<=[.?!;])\s+|\n+|(?<=\?)")] private static partial Regex Sentence();
    [GeneratedRegex(@"\p{L}{2,}")] private static partial Regex Words();
    [GeneratedRegex(@"\s{2,}")] private static partial Regex Spaces();
}
