using System.Text;
using System.Text.RegularExpressions;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>
/// Приводит русский вопрос к кириллице перед поиском (S17, задание владельца 07.11.2026) — локально, без модели:
/// <list type="number">
/// <item><b>Неправильная раскладка:</b> латиница, набранная в русской раскладке («Срещ ег ьщоуыср» = «Chto tu mojesch»).
/// Признак — в куске текста много букв щ, ф, ы, ш, ь (на их местах стоят частые латинские o, a, s, i, m); после перевода на
/// латинскую раскладку в куске должно быть хотя бы одно частое русское слово латиницей (chto, po, tak…).</item>
/// <item><b>Транслит:</b> русский текст латиницей («ja tyt interesyjus odnim woprosom»). Признак — частых русских слов
/// латиницей не меньше двух и вдвое больше, чем немецких и английских; немецкие вопросы не трогаются.</item>
/// </list>
/// Общие правила, не подгонка под набор вопросов. Неоднозначности (j — й или ж, y — ы или у) решаются грубо: поиск по смыслу
/// терпит неточное написание.
/// </summary>
public static partial class ScriptNormalizer
{
    // Клавиши: русская раскладка → латинская (ЙЦУКЕН → QWERTY)
    private const string RuKeys = "йцукенгшщзхъфывапролджэячсмитьбю";
    private const string EnKeys = "qwertyuiop[]asdfghjkl;'zxcvbnm,.";

    /// <summary>Частые русские слова латиницей (без совпадающих с немецкими и английскими: in, da, so, no, an).</summary>
    private static readonly HashSet<string> RussianWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "chto", "cto", "shto", "kak", "esli", "jesli", "ja", "ya", "ty", "tu", "mne", "menya", "menja", "moi", "moj", "moy", "moja",
        "moya", "moe", "moje", "eto", "eti", "etot", "ne", "net", "ili", "na", "iz", "za", "po", "ot", "dlya", "dlja", "kogda", "gde",
        "kuda", "pochemu", "potomu", "skolko", "mozhno", "mojno", "mojna", "nado", "nuzhno", "nujno", "tut", "tyt", "zdes", "uzhe",
        "uje", "ochen", "tolko", "tozhe", "takzhe", "takje", "budet", "byl", "bylo", "est", "chem", "chtoby", "deti", "rebenok",
        "germanii", "germaniya", "germanija", "smotri", "privet", "pomogi", "pozhaluysta", "obyazan", "objazan", "tom", "tomu", "tomy",
        "odnim", "voprosom", "woprosom", "vopros", "wopros", "sdelat", "sdelot", "mojesch", "mozhesh", "tak", "vsё", "vse", "eshe",
    };

    private static readonly HashSet<string> GermanEnglishWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "ich", "du", "er", "sie", "es", "wir", "ihr", "und", "oder", "der", "die", "das", "den", "dem", "des", "ein", "eine", "ist",
        "sind", "nicht", "mit", "von", "zu", "im", "auf", "was", "wie", "wo", "warum", "wenn", "mal", "schau", "bin", "habe", "hat",
        "werde", "kann", "darf", "bitte", "mir", "mich", "dich", "the", "is", "are", "what", "how", "my", "can", "of", "and", "to",
    };

    // Буквы, которые в русском редки, а в латинице на русской раскладке частые (o, a, s, i, m)
    private const string LayoutMarkers = "щфышьъжэюх";

    /// <summary>Вопрос в кириллице или null — менять нечего.</summary>
    public static string? Normalize(string query)
    {
        var layoutFixed = FixLayout(query);
        var text = layoutFixed ?? query;
        var translit = Transliterate(text);
        var result = translit ?? layoutFixed;
        return result is not null && !string.Equals(result, query, StringComparison.Ordinal) ? result : null;
    }

    /// <summary>Куски текста в неправильной раскладке → латиница (сам перевод в кириллицу — <see cref="Transliterate"/>).</summary>
    public static string? FixLayout(string text)
    {
        // Слова кириллицей; «подозрительное» — с началом на ь/ъ/ы (в русском так не бывает) или с долей букв-признаков от 1/4
        var tokens = CyrillicWord().Matches(text).ToList();
        bool Suspicious(string w)
        {
            var lower = w.ToLowerInvariant();
            // от 4 букв: в коротких обычных словах одна буква уже даёт долю («уже», «эти»)
            return "ьъы".Contains(lower[0]) || lower.Length >= 4 && lower.Count(c => LayoutMarkers.Contains(c)) * 4 >= lower.Length;
        }
        var flags = tokens.Select(t => Suspicious(t.Value)).ToList();
        var sb = new StringBuilder();
        var last = 0;
        var changed = false;
        for (var i = 0; i < tokens.Count;)
        {
            if (!flags[i]) { i++; continue; }
            // Кусок: подозрительные слова, между ними — не больше двух обычных (короткие «зщ» = «po» не узнать по буквам)
            var end = i;
            for (var j = i + 1; j < tokens.Count && j <= end + 3; j++)
                if (flags[j]) end = j;
            var start = tokens[i].Index;
            var stop = tokens[end].Index + tokens[end].Length;
            var run = text[start..stop];
            var letters = run.Count(char.IsLetter);
            var markers = run.Count(c => LayoutMarkers.Contains(char.ToLowerInvariant(c)));
            var latin = ToLatinKeys(run);
            if (end > i && letters >= 12 && markers * 5 >= letters && Word().Matches(latin).Any(w => RussianWords.Contains(w.Value)))
            {
                sb.Append(text, last, start - last).Append(latin);
                last = stop;
                changed = true;
            }
            i = end + 1;
        }
        if (!changed) return null;
        sb.Append(text, last, text.Length - last);
        return sb.ToString();
    }

    private static string ToLatinKeys(string run)
    {
        var sb = new StringBuilder(run.Length);
        foreach (var c in run)
        {
            var i = RuKeys.IndexOf(char.ToLowerInvariant(c));
            sb.Append(i < 0 || !char.IsLetter(c) ? c : char.IsUpper(c) ? char.ToUpperInvariant(EnKeys[i]) : EnKeys[i]);
        }
        return sb.ToString();
    }

    /// <summary>Русский транслит → кириллица, если текст похож на русский латиницей; иначе null.</summary>
    public static string? Transliterate(string text)
    {
        var words = Word().Matches(text).Select(w => w.Value).ToList();
        var russian = words.Count(RussianWords.Contains);
        var german = words.Count(GermanEnglishWords.Contains);
        if (russian < 2 || russian < 2 * german) return null;
        var result = Word().Replace(text, m => TranslitWord(m.Value));
        return result == text ? null : result;
    }

    // Сначала длинные сочетания
    private static readonly (string Latin, string Cyrillic)[] Pairs =
    [
        ("shch", "щ"), ("sch", "щ"), ("zh", "ж"), ("kh", "х"), ("ch", "ч"), ("sh", "ш"), ("ts", "ц"), ("tz", "ц"),
        ("ya", "я"), ("ja", "я"), ("yu", "ю"), ("ju", "ю"), ("yo", "ё"), ("jo", "ё"), ("ye", "е"),
    ];

    private const string Vowels = "aeiouy";

    private static string TranslitWord(string word)
    {
        var lower = word.ToLowerInvariant();
        if (!lower.All(c => c is >= 'a' and <= 'z')) return word; // не латиница (уже кириллица, цифры)
        var sb = new StringBuilder();
        for (var i = 0; i < lower.Length;)
        {
            // «je»: в начале слова — е («jesli»), внутри — же («mojesch», «takje», «uje»); «sch» в конце — ш («mojesch»),
            // перед согласной — тоже ш («schkoly» → «школы»: «щк» в русском не бывает)
            if (string.CompareOrdinal(lower, i, "je", 0, 2) == 0)
            {
                sb.Append(i == 0 ? "е" : "же");
                i += 2;
                continue;
            }
            if (string.CompareOrdinal(lower, i, "sch", 0, 3) == 0 && (i + 3 == lower.Length || !Vowels.Contains(lower[i + 3])))
            {
                sb.Append('ш');
                i += 3;
                continue;
            }
            var pair = Pairs.FirstOrDefault(p => string.CompareOrdinal(lower, i, p.Latin, 0, p.Latin.Length) == 0);
            if (pair.Latin is not null)
            {
                sb.Append(pair.Cyrillic);
                i += pair.Latin.Length;
                continue;
            }
            var c = lower[i];
            var atEnd = i == lower.Length - 1;
            var afterVowel = i > 0 && Vowels.Contains(lower[i - 1]);
            sb.Append(c switch
            {
                'a' => "а", 'b' => "б", 'v' or 'w' => "в", 'g' => "г", 'd' => "д", 'e' => "е", 'z' => "з", 'i' => "и",
                // j: в конце слова — й («moj»), перед согласной — ж («mojno»), перед гласной обработано парами выше
                'j' => atEnd ? "й" : "ж",
                'k' or 'q' => "к", 'l' => "л", 'm' => "м", 'n' => "н", 'o' => "о", 'p' => "п", 'r' => "р", 's' => "с", 't' => "т",
                'u' => "у", 'f' => "ф", 'h' => "х", 'c' => "ц", 'x' => "кс",
                // y: после гласной в конце слова — й («moy»), иначе — ы
                'y' => atEnd && afterVowel ? "й" : "ы",
                _ => c.ToString(),
            });
            i++;
        }
        var cyr = sb.ToString();
        return char.IsUpper(word[0]) ? char.ToUpperInvariant(cyr[0]) + cyr[1..] : cyr;
    }

    [GeneratedRegex(@"\p{IsCyrillic}+")] private static partial Regex CyrillicWord();
    [GeneratedRegex(@"[A-Za-z]+")] private static partial Regex Word();
}
