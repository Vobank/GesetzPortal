using System.Text;
using System.Text.RegularExpressions;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>Настройки поиска, секция "Search".</summary>
public sealed class SearchOptions
{
    public const string Section = "Search";

    /// <summary>
    /// Словарь синонимов (решение Q14): слово из вопроса («Hartz IV», «Kaution») добавляет нормы термина
    /// к найденным, не вытесняя их. Выключается для замера поиска «до и после».
    /// </summary>
    public bool UseSynonyms { get; set; } = true;

    /// <summary>Сколько норм словаря добавлять к результатам поиска (в консультации — к показанным нормам).</summary>
    public int MaxSynonymNorms { get; set; } = 3;

    /// <summary>
    /// Насколько поднимать нормы «важных» законов при поиске по всем законам (решение S11, <see cref="LawImportance"/>):
    /// оценка нормы умножается до 1 + вес. 0 — выключено. На поиск консультации по ядру (S10) не влияет.
    /// </summary>
    /// <remarks>Замер 02.11.2026 на 30 + 20 + 10 вопросах (docs/eval/search-law-importance-2026-11-02/): 0,15–0,2 — лучше
    /// всего, 0,5 и выше — хуже, чем без веса.</remarks>
    /// Решение владельца 02.11.2026 (Q20): на сайте вместо «веса» — блок главных законов (S12), «вес» выключен.
    public double LawImportanceWeight { get; set; } = 0;

    /// <summary>
    /// Нормы 36 главных законов (<c>LawCatalog.MainLaws</c>) — отдельным блоком перед остальными при поиске по всем законам
    /// (вариант, который владелец попросил сравнить с «весом», 02.11.2026). На поиск консультации по ядру не влияет.
    /// </summary>
    public MainLawsBlock MainLawsBlock { get; set; } = MainLawsBlock.WithinPage;

    /// <summary>
    /// Порог «подходящих норм» на странице поиска (S13, решения владельца 03.11.2026): если пять ближайших по смыслу норм
    /// в среднем дальше этого порога от исходного вопроса и дальше <see cref="MaxRelevantRewrittenDistance"/> от
    /// переписанного (и нет прямой ссылки и слова из словаря), страница говорит «Подходящих норм не нашли» и не предлагает
    /// платный ответ. Сдвинут в пользу правовых вопросов: 376 правовых проходят с запасом не меньше 0,05
    /// (тест Relevance_threshold_…, docs/decisions.md, S13).
    /// </summary>
    public double MaxRelevantDistance { get; set; } = 0.52;

    /// <summary>То же для переписанного вопроса (S8) — модель переписывания gemma4:12b; при другой модели подобрать заново.</summary>
    public double MaxRelevantRewrittenDistance { get; set; } = 0.48;

    /// <summary>
    /// Искать и по «паспортам» норм на русском — переведённые закон, раздел и заголовок (решение владельца 03.11.2026,
    /// S14a: сначала способы без передачи данных). Только для вопросов кириллицей.
    /// </summary>
    public bool UseTranslatedTitles { get; set; } = true;

    /// <summary>Вес списков по «паспортам» норм в общем рейтинге (RRF): по смыслу и по словам (S14a).</summary>
    public double TranslatedMeaningWeight { get; set; } = 1.0;
    public double TranslatedTextWeight { get; set; } = 0.5;

    /// <summary>
    /// Исправлять опечатки в вопросах кириллицей по словарю переводов и синонимов (S14c, без модели и без передачи
    /// данных); исправленный вопрос ищется дополнительно.
    /// </summary>
    public bool UseTypoCorrection { get; set; } = true;

    /// <summary>
    /// Нормы одного закона в первых N местах — по близости абзаца к вопросу (S16b, 06.11.2026); 0 — выключено. Замер на
    /// 18 + 20 вопросах (первые 5): окно 20 без зазора — 8 / 14 (ваши хуже), с зазором 0,04 — 10 / 14 (было 10 / 12).
    /// </summary>
    public int WithinLawWindow { get; set; } = 20;

    /// <summary>
    /// Насколько ближе (косинусное расстояние) должна быть норма, чтобы обогнать норму того же закона (S16b): без зазора почти
    /// равные расстояния (0,400 и 0,402) перемешивали удачный порядок — 0,02: 9 / 13, 0,04 и 0,06: 10 / 14.
    /// </summary>
    public double WithinLawMinGap { get; set; } = 0.04;

    /// <summary>
    /// Термины словаря, найденные в вопросе, — дополнительный список поиска (S16c, 06.11.2026): без этого словарь только
    /// дописывает свои нормы после найденного и на порядок первых результатов не влияет. Не используется, если вопрос
    /// переписан моделью (там термины уже есть).
    /// </summary>
    public bool DictionaryExpansion { get; set; }

    /// <summary>Вес списка по терминам словаря относительно исходного вопроса (S16c).</summary>
    public double DictionaryExpansionWeight { get; set; } = 1.0;

    /// <summary>
    /// Транслит и неправильная раскладка → кириллица перед поиском (S17, 07.11.2026, <see cref="ScriptNormalizer"/>).
    /// Замер на четырёх наборах: Off, Merge и Replace — одинаково (ни один набор не хуже и не лучше); из 1 416 текстов
    /// репозитория меняются только 3 помеченных вопроса. Оставлен Merge — исходный вопрос не теряется.
    /// </summary>
    public ScriptNormalization ScriptNormalization { get; set; } = ScriptNormalization.Merge;

    /// <summary>
    /// Надпись «это право земель» над результатами (Q27, решение владельца 07.11.2026): темы и порталы — Search/land-law.json,
    /// порог — LandLawMatcher (0,60, подбор land-law-eval).
    /// </summary>
    public bool LandLawHints { get; set; } = true;

    /// <summary>
    /// Вес списка по переписанному моделью вопросу относительно исходного (замер «потолка» 07.11.2026, S18): при 1 хороший
    /// немецкий перевод тонул среди списков по исходному вопросу (паспорта, опечатки); 3 — по замеру (Haiku: третий набор
    /// 8 → 15 из 20). Переписывание — только по кнопке «Искать точнее» (P9); на сервере выключено.
    /// </summary>
    public double RewriteWeight { get; set; } = 3.0;

    /// <summary>
    /// Норма, названная моделью («Искать точнее», вариант Norms), поднимается в первую пятёрку, только если расстояние по
    /// смыслу до вопроса (абзац или паспорт) не больше этого (решение владельца 07.11.2026, S21; порог — по замеру).
    /// </summary>
    public double CandidateMaxDistance { get; set; } = 0.55;

    /// <summary>С какого места идут далёкие нормы модели (S21): 6 — сразу после первой пятёрки.</summary>
    public int FarCandidatePosition { get; set; } = 6;

    /// <summary>Убрать приветствия и искать по частям вопроса (замер «потолка», вариант «в», 07.11.2026) — только для замера.</summary>
    public bool SplitQuestion { get; set; }

    /// <summary>Прогреть индексы поиска в базе при запуске сайта (D49a; на сервере — true, локально и в тестах — нет).</summary>
    public bool PrewarmOnStart { get; set; }
}

/// <summary>Что делать с вопросом в транслите или неправильной раскладке (S17).</summary>
public enum ScriptNormalization
{
    Off,
    /// <summary>Исправленный вопрос — ещё один список поиска, исходный остаётся.</summary>
    Merge,
    /// <summary>Искать по исправленному вопросу вместо исходного.</summary>
    Replace,
}

/// <summary>Как выделять нормы главных законов в выдаче.</summary>
public enum MainLawsBlock
{
    Off,
    /// <summary>Среди показываемых результатов (первые N): сначала нормы главных законов, потом остальные — порядок внутри сохраняется.</summary>
    WithinPage,
    /// <summary>Все найденные нормы главных законов — выше любых норм остальных законов.</summary>
    AllCandidates,
}

/// <summary>Запись словаря для поиска: слово → термин, пояснение, нормы-якоря.</summary>
public sealed record SynonymEntry(string Alias, string LanguageCode, string Term, string? Note, bool IsReviewed, IReadOnlyList<int> NormIds);

/// <summary>Слово словаря, найденное в вопросе.</summary>
public sealed record SynonymMatch(string Alias, string Matched, string Term, string? Note, bool IsReviewed, IReadOnlyList<int> NormIds);

/// <summary>
/// Поиск слов словаря в вопросе. Сравнение без регистра и умляутов (ä = ae, ß = ss), по словам подряд:
/// <list type="bullet">
/// <item>слова короче 4 букв («ALG», «IV», «a») — только целиком;</item>
/// <item>немецкий, английский и др.: слово вопроса начинается со слова словаря («Kaution» → «Kautionsrückzahlung»);</item>
/// <item>русский, украинский, турецкий: совпадает основа без двух последних букв, если слово словаря от 8 букв
///   («разрешение» → «разрешения», «vatandaşlık» → «vatandaşlığına»), без одной — если от 6 до 7 букв
///   («развод» → «развода», но не «разве»);</item>
/// <item>звёздочка в конце слова словаря — явная основа на любом языке: «увол*» → «уволили», «увольнение»
///   (основа — не короче 4 букв).</item>
/// </list>
/// </summary>
public static partial class SynonymMatcher
{
    private static readonly HashSet<string> InflectedLanguages = ["ru", "uk", "tr", "pl", "hr"];

    public static IReadOnlyList<SynonymMatch> Match(string text, IReadOnlyList<SynonymEntry> entries)
    {
        var tokens = Tokenize(text);
        var matches = new List<SynonymMatch>();
        foreach (var e in entries)
        {
            var alias = Tokenize(e.Alias);
            if (alias.Count == 0 || alias.Count > tokens.Count) continue;
            var inflected = InflectedLanguages.Contains(e.LanguageCode);
            var stem = e.Alias.TrimEnd().EndsWith('*') && alias[^1].Norm.Length >= 4;

            for (var start = 0; start + alias.Count <= tokens.Count; start++)
            {
                var ok = true;
                for (var i = 0; i < alias.Count && ok; i++)
                    ok = stem && i == alias.Count - 1
                        ? tokens[start + i].Norm.StartsWith(alias[i].Norm, StringComparison.Ordinal)
                        : WordMatches(tokens[start + i].Norm, alias[i].Norm, inflected);
                if (!ok) continue;

                var matched = string.Join(" ", tokens.Skip(start).Take(alias.Count).Select(t => t.Original));
                matches.Add(new SynonymMatch(e.Alias, matched, e.Term, e.Note, e.IsReviewed, e.NormIds));
                break;
            }
        }

        // Один термин — одна запись (самое длинное из совпавших слов)
        return matches
            .GroupBy(m => m.Term)
            .Select(g => g.OrderByDescending(m => m.Matched.Length).First())
            .ToList();
    }

    private static bool WordMatches(string word, string alias, bool inflected)
    {
        if (alias.Length < 4) return word == alias;
        // «развод» без двух букв — «разв» — совпадал бы с «Разве»: короткие слова теряют одну букву
        if (inflected && alias.Length >= 8) return word.StartsWith(alias[..^2], StringComparison.Ordinal);
        if (inflected && alias.Length >= 6) return word.StartsWith(alias[..^1], StringComparison.Ordinal);
        return word.StartsWith(alias, StringComparison.Ordinal);
    }

    private sealed record Token(string Original, string Norm);

    private static List<Token> Tokenize(string text) =>
        WordRegex().Matches(text).Select(m => new Token(m.Value, Normalize(m.Value))).ToList();

    /// <summary>Нижний регистр, умляуты как ae/oe/ue, ß как ss, апострофы внутри слова убраны.</summary>
    public static string Normalize(string word)
    {
        var sb = new StringBuilder(word.Length + 4);
        foreach (var c in word.ToLowerInvariant())
        {
            switch (c)
            {
                case 'ä': sb.Append("ae"); break;
                case 'ö': sb.Append("oe"); break;
                case 'ü': sb.Append("ue"); break;
                case 'ß': sb.Append("ss"); break;
                case '\'' or '’' or 'ʼ': break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    // Слово: буквы и цифры, апостроф внутри слова (украинское «возз'єднання»)
    [GeneratedRegex(@"[\p{L}\p{N}]+(?:['’ʼ][\p{L}\p{N}]+)*")]
    private static partial Regex WordRegex();
}

/// <summary>
/// Словарь синонимов из базы (таблицы LegalTermAliases и LegalTermNorms), с кэшем на 10 минут:
/// словарь меняется только при синхронизации из файла (импортёр).
/// </summary>
public sealed class SynonymDictionary
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(10);
    private IReadOnlyList<SynonymEntry>? _entries;
    private DateTimeOffset _loadedAt;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<IReadOnlyList<SynonymEntry>> GetAsync(GesetzPortalDbContext db, CancellationToken ct)
    {
        if (_entries is not null && DateTimeOffset.UtcNow - _loadedAt < CacheFor) return _entries;
        await _lock.WaitAsync(ct);
        try
        {
            if (_entries is not null && DateTimeOffset.UtcNow - _loadedAt < CacheFor) return _entries;
            var rows = await db.LegalTermAliases.AsNoTracking()
                .Select(a => new
                {
                    a.Text, a.LanguageCode, a.Note, a.IsReviewed, a.LegalTerm.Term,
                    Norms = a.LegalTerm.Norms.OrderBy(n => n.Order).Select(n => n.NormId).ToList(),
                })
                .ToListAsync(ct);
            _entries = rows.Select(r => new SynonymEntry(r.Text, r.LanguageCode, r.Term, r.Note, r.IsReviewed, r.Norms)).ToList();
            _loadedAt = DateTimeOffset.UtcNow;
            return _entries;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Сбросить кэш (после синхронизации словаря).</summary>
    public void Invalidate() => _entries = null;
}
