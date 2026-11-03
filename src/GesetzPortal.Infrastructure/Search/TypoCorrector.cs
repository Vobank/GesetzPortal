using System.Text;
using System.Text.RegularExpressions;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>
/// Бесплатное исправление опечаток в вопросах кириллицей (решение владельца 03.11.2026, S14c) — без модели и без
/// передачи данных. Словарь — слова переводов заголовков законов и словаря синонимов (то, что поиск умеет найти).
/// Слово вопроса, которого в словаре нет, заменяется словом словаря на расстоянии одной правки (замена, пропуск,
/// лишняя буква, перестановка соседних); основы словаря синонимов («высел*») сравниваются по началу слова — так
/// исправляется и настоящее слово «веселить» → «выселить», если рядом в словаре есть юридическая основа. Частые ошибки
/// окончаний «-лса», «-тса» → «-лся», «-тся». Результат — дополнительный вопрос для поиска; исходный не заменяется.
/// </summary>
public sealed partial class TypoCorrector
{
    private readonly HashSet<string> _words;
    private readonly Dictionary<string, List<string>> _deletes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _frequency;
    private readonly List<string> _stems;

    /// <param name="words">Слова словаря с частотой (сколько раз встретились в переводах).</param>
    /// <param name="stems">Основы из словаря синонимов («высел», «увол»), не короче 4 букв.</param>
    public TypoCorrector(IReadOnlyDictionary<string, int> words, IEnumerable<string> stems)
    {
        _frequency = words.Where(w => w.Key.Length >= 4).ToDictionary(w => Normalize(w.Key), w => w.Value, StringComparer.Ordinal);
        _words = [.. _frequency.Keys];
        foreach (var word in _words)
            foreach (var d in Deletes(word))
            {
                if (!_deletes.TryGetValue(d, out var list)) _deletes[d] = list = [];
                list.Add(word);
            }
        _stems = [.. stems.Select(Normalize).Where(s => s.Length >= 4).Distinct().OrderByDescending(s => s.Length)];
    }

    public int VocabularySize => _words.Count;

    /// <summary>Вопрос с исправленными словами; null — исправлять нечего (или вопрос не кириллицей).</summary>
    public string? Correct(string query)
    {
        var changed = false;
        var result = WordRegex().Replace(query, m =>
        {
            var original = m.Value;
            var word = Normalize(original);
            if (word.Length < 5 || !IsCyrillic(word) || _words.Contains(word)) return original;
            var fixedWord = FixEnding(word) ?? FromStem(word) ?? Nearest(word);
            if (fixedWord is null || fixedWord == word) return original;
            changed = true;
            return fixedWord;
        });
        return changed ? result : null;
    }

    /// <summary>«сламалса» → «сламался», «скриватса» → «скриватся» (дальше слово может исправиться и по словарю).</summary>
    private string? FixEnding(string word)
    {
        var m = EndingRegex().Match(word);
        if (!m.Success) return null;
        var fixedWord = word[..^2] + "ся";
        return FromStem(fixedWord) ?? Nearest(fixedWord) ?? fixedWord;
    }

    /// <summary>Основа словаря синонимов, отличающаяся от начала слова одной правкой (две — для основ от 8 букв).</summary>
    private string? FromStem(string word)
    {
        foreach (var stem in _stems)
        {
            if (word.Length > stem.Length && word.StartsWith(stem, StringComparison.Ordinal)) return null;   // слово известно словарю
        }
        foreach (var stem in _stems)
        {
            // Короткие основы («увол») — только точное совпадение: «умолять» не должно стать «уволять»
            if (stem.Length < 5 || word[0] != stem[0]) continue;
            var limit = stem.Length >= 8 ? 2 : 1;
            // Начало слова той же длины, на букву короче или длиннее (пропущенная или лишняя буква)
            for (var k = stem.Length - 1; k <= stem.Length + 1; k++)
            {
                if (k < 4 || k > word.Length) continue;
                if (Distance(word[..k], stem) <= limit) return stem + word[k..];
            }
        }
        return null;
    }

    /// <summary>Слово словаря на расстоянии одной правки; из нескольких — самое частое.</summary>
    private string? Nearest(string word)
    {
        var candidates = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in Deletes(word).Append(word))
            if (_deletes.TryGetValue(d, out var list))
                foreach (var w in list)
                    if (w[0] == word[0] && Distance(w, word) <= 1) candidates.Add(w);
        if (_words.Contains(word)) return word;
        return candidates.OrderByDescending(c => _frequency.GetValueOrDefault(c)).ThenBy(c => c, StringComparer.Ordinal).FirstOrDefault();
    }

    private static IEnumerable<string> Deletes(string word)
    {
        for (var i = 0; i < word.Length; i++) yield return word.Remove(i, 1);
    }

    /// <summary>Расстояние Дамерау — Левенштейна (с перестановкой соседних букв).</summary>
    public static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        return d[a.Length, b.Length];
    }

    public static string Normalize(string word) => word.ToLowerInvariant().Replace('ё', 'е');

    private static bool IsCyrillic(string word) => word.All(ch => ch is >= 'а' and <= 'я' or 'і' or 'ї' or 'є' or 'ґ' or '-');

    /// <summary>Слова переводов: «закон › раздел › заголовок» → слова кириллицей с частотой.</summary>
    public static Dictionary<string, int> CountWords(IEnumerable<string> texts)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var text in texts)
            foreach (Match m in WordRegex().Matches(text))
            {
                var w = Normalize(m.Value);
                if (w.Length >= 4 && IsCyrillic(w)) result[w] = result.GetValueOrDefault(w) + 1;
            }
        return result;
    }

    [GeneratedRegex(@"\p{L}[\p{L}\-]*")]
    private static partial Regex WordRegex();

    [GeneratedRegex("(л|т|ш|с|н)са$")]
    private static partial Regex EndingRegex();
}
