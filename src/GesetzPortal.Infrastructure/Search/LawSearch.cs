using System.Net;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pgvector;

namespace GesetzPortal.Infrastructure.Search;

/// <summary>Найденная норма. <see cref="SnippetHtml"/> — безопасный HTML (найденные слова в &lt;mark&gt;).</summary>
public sealed record SearchHit(
    string LawSlug,
    string LawAbbreviation,
    string LawTitle,
    string Designation,
    string? NormTitle,
    string Segment,
    string? SubsectionNumber,
    string SnippetHtml,
    bool ByText,
    bool ByMeaning,
    bool ByCitation,
    int NormId,
    bool BySynonym = false,
    double? MeaningDistance = null,
    bool IsMainLaw = false)
{
    // IsMainLaw — норма одного из 36 главных законов (LawCatalog.MainLaws): блок «Hauptgesetze» на странице поиска (S12).
    // MeaningDistance — косинусное расстояние ближайшего абзаца нормы до исходного вопроса (0 — то же самое, ~0,3 — близко,
    // от ~0,5 — о другом); null — норма не найдена по смыслу исходного вопроса.
    public Citation Citation => new(LawAbbreviation, Designation);
}

/// <summary>Какие части поиска использовать (для сравнения качества).</summary>
[Flags]
public enum SearchSources
{
    Text = 1,
    Meaning = 2,
    Citation = 4,
    All = Text | Meaning | Citation,
}

/// <summary>По каким законам искать.</summary>
public enum SearchScope
{
    /// <summary>Все загруженные законы (страница поиска).</summary>
    AllLaws,

    /// <summary>
    /// Только законы ядра консультации (<see cref="Law.IsConsultationEnabled"/>): нормы остальных ~6100 законов
    /// не занимают места среди найденного и не вытесняют нормы ядра.
    /// </summary>
    ConsultationCore,
}

/// <param name="MeaningUsed">Смысловой поиск сработал (Ollama доступна).</param>
/// <param name="Synonyms">Слова словаря синонимов, найденные в запросе (их нормы — в конце <paramref name="Hits"/>).</param>
/// <param name="Rewritten">Переписанный моделью запрос, по которому искали дополнительно (S8); null — не переписывался.</param>
/// <param name="DictionaryNormIds">Все нормы словаря для слов запроса (и переписанного запроса) по порядку — и те, что
/// поиск нашёл сам: они в <paramref name="Hits"/> без пометки <see cref="SearchHit.BySynonym"/>.</param>
/// <param name="MeaningCloseness">Среднее расстояние по смыслу пяти ближайших норм до исходного вопроса (S13) — до переписывания,
/// словаря и перестановок; null — поиск по смыслу не работал.</param>
/// <param name="RewrittenCloseness">То же для переписанного вопроса (S8, немецкие юридические термины); null — вопрос
/// не переписывался.</param>
public sealed record SearchResult(string Query, IReadOnlyList<SearchHit> Hits, bool MeaningUsed,
    IReadOnlyList<SynonymMatch>? Synonyms = null, string? Rewritten = null, IReadOnlyList<int>? DictionaryNormIds = null,
    double? MeaningCloseness = null, double? RewrittenCloseness = null, bool RewriterSaysNotLegal = false,
    IReadOnlyList<float>? QueryEmbedding = null)
{
    // QueryEmbedding — вектор исходного вопроса (bge-m3, свой сервер): для определения темы (D37) без второго расчёта
    /// <summary>Сколько норм назвала модель (вариант «Norms»), какие из них есть в базе, и её строка как есть.</summary>
    public int NormCandidatesClaimed { get; init; }
    public IReadOnlyList<int> NormCandidates { get; init; } = [];
    /// <summary>Нормы модели, далёкие от вопроса по смыслу (S21): не выше 6-го места.</summary>
    public IReadOnlyList<int> NormCandidatesFar { get; init; } = [];
    public string? NormCandidatesText { get; init; }

    /// <summary>
    /// Вектор вопроса после исправления транслита, раскладки (S17) и опечаток (S14c), если исправлялся: тема и право земель по нему, когда
    /// по исходному не определились (o4-7: «deti ne chodad v schkoly» — 0,576 при пороге 0,60, кириллицей — 0,656).
    /// </summary>
    public IReadOnlyList<float>? NormalizedQueryEmbedding { get; init; }

    public IReadOnlyList<SynonymMatch> Terms => Synonyms ?? [];

    /// <summary>
    /// Есть ли среди найденного подходящие нормы (S13): прямая ссылка в запросе («§ 573 BGB»), слово из словаря синонимов,
    /// пять ближайших по смыслу норм в среднем не дальше <paramref name="maxDistance"/> от исходного вопроса или не дальше
    /// <paramref name="maxRewrittenDistance"/> от переписанного (немецкие юридические термины, S8; если модель переписывания
    /// ответила «не правовой вопрос» — переписанного нет). Поиск по смыслу не работал — считаем, что есть: судить не по чему.
    /// </summary>
    /// <remarks>Второй признак нужен для языков, которые модель векторов хуже связывает с немецким текстом (испанский,
    /// португальский, румынский, турецкий): их вопросы с плиток тем по исходному тексту далеки (до 0,548), по переписанному
    /// — близки. Подбор — docs/decisions.md, S13.</remarks>
    public bool HasRelevantHits(double maxDistance, double maxRewrittenDistance)
    {
        if (Hits.Count == 0) return false;
        if (Hits.Any(h => h.ByCitation) || Terms.Count > 0) return true;
        if (!MeaningUsed || MeaningCloseness is not { } closeness) return true;
        return closeness <= maxDistance || RewrittenCloseness is { } rewritten && rewritten <= maxRewrittenDistance;
    }

    /// <summary>
    /// Нормы для консультации: первые <paramref name="count"/> найденных поиском и сверх них до
    /// <paramref name="maxDictionary"/> норм словаря, которых среди этих первых нет (норма словаря, найденная поиском
    /// на 7–12-м месте, иначе потерялась бы). Найденное нормами словаря не вытесняется (S7).
    /// </summary>
    public IReadOnlyList<SearchHit> ContextHits(int count, int maxDictionary, Func<SearchHit, bool>? allowed = null)
    {
        var usable = Hits.Where(h => allowed?.Invoke(h) ?? true).ToList();
        var found = usable.Where(h => !h.BySynonym).Take(count).ToList();
        var foundIds = found.Select(h => h.NormId).ToHashSet();
        var extra = (DictionaryNormIds ?? [])
            .Where(id => !foundIds.Contains(id))
            .Select(id => usable.FirstOrDefault(h => h.NormId == id))
            .OfType<SearchHit>()
            .Take(maxDictionary);
        return [.. found, .. extra];
    }
}

/// <summary>
/// Гибридный поиск по действующим редакциям (решение S2):
/// <list type="number">
/// <item>по словам — немецкий полнотекстовый индекс, слова вопроса через «ИЛИ», ранжирование ts_rank_cd;</item>
/// <item>по смыслу — вектор вопроса (bge-m3) против векторов абзацев: по всем законам — индекс HNSW (S3a),
///   по ядру консультации — точный перебор;</item>
/// <item>прямая ссылка в запросе ("§ 573 BGB") — эта норма первой.</item>
/// </list>
/// Списки сводятся к нормам и объединяются методом RRF: 1 / (60 + место) из каждого списка.
/// Если включён словарь синонимов (Q14), нормы найденных в запросе слов словаря добавляются
/// после результатов поиска — не больше <see cref="SearchOptions.MaxSynonymNorms"/>, не вытесняя найденное.
/// Если подключено переписывание вопроса (S8, <see cref="IQueryRewriter"/>), поиск идёт и по исходному,
/// и по переписанному запросу; два списка норм объединяются тем же RRF.
/// </summary>
public sealed partial class LawSearch(
    GesetzPortalDbContext db,
    IEmbeddingClient embeddings,
    EmbeddingOptions options,
    SearchOptions searchOptions,
    SynonymDictionary synonyms,
    ILogger<LawSearch> logger,
    IQueryRewriter? rewriter = null)
{
    private static readonly HashSet<string> MainLawSlugs = new(Gii.LawCatalog.MainLaws, StringComparer.OrdinalIgnoreCase);

    /// <summary>Сколько абзацев брать из каждого списка до объединения.</summary>
    public const int CandidateLimit = 60;

    private const int RrfK = 60;

    // Веса списков в RRF. Поиск по смыслу работает на любом языке и надёжнее всего (замер 01.11.2026:
    // 26 из 30 против 2 из 30 по словам); слова и заголовки — дополнение для немецких запросов.
    private const double MeaningWeight = 1.0;
    private const double TextWeight = 0.5;
    private const double TitleWeight = 0.5;

    /// <summary>
    /// «Паспорта» норм на русском (S14a): по смыслу и по словам. Только для вопросов кириллицей — переводы есть на ru.
    /// </summary>

    private const string TranslatedLanguage = "ru";

    /// <summary>До какого времени не обращаться к Ollama после отказа (общий для всех запросов).</summary>
    private static DateTimeOffset _meaningUnavailableUntil;
    // Маркеры найденных слов в ts_headline: символы, которых нет в текстах законов
    private const char MarkStart = '⟦';
    private const char MarkEnd = '⟧';

    /// <param name="rewrittenQuery">Уже переписанный вопрос (S8) — второй раз модель не вызывается.</param>
    /// <param name="allowRewrite">false — не переписывать (кроме <paramref name="rewrittenQuery"/>).</param>
    public async Task<SearchResult> SearchAsync(string query, int limit, CancellationToken ct,
        SearchSources sources = SearchSources.All, SearchScope scope = SearchScope.AllLaws,
        string? rewrittenQuery = null, bool allowRewrite = true)
    {
        query = query.Trim();
        if (query.Length > 500) query = query[..500];
        if (query.Length == 0) return new(query, [], false);

        // Транслит и неправильная раскладка → кириллица (S17): Replace — искать по исправленному, Merge — ещё одним списком
        var normalized = searchOptions.ScriptNormalization != ScriptNormalization.Off ? ScriptNormalizer.Normalize(query) : null;
        var main = await RankAsync(normalized is not null && searchOptions.ScriptNormalization == ScriptNormalization.Replace ? normalized : query,
            sources, scope, ct);

        // Переписанный вопрос (S8): второй список норм, объединение RRF. Прямые ссылки («§ 573 BGB») и запрос
        // из одного слова не переписываются — там человек уже назвал, что ищет.
        var rewrite = rewrittenQuery is not null ? new QueryRewrite(true, rewrittenQuery)
            : allowRewrite && rewriter is not null && sources == SearchSources.All && ShouldRewrite(query)
                ? await rewriter.RewriteAsync(query, ct)
                : null;
        // Модель переписывания отдельным полем говорит, что вопрос не о праве (решение владельца 03.11.2026) — по
        // переписанному не ищем и для порога «подходящих норм» (S13a) его не учитываем
        var notLegal = rewrite is { IsLegal: false };
        var rewritten = rewrite?.Query;
        if (rewritten is not null && string.Equals(rewritten, query, StringComparison.OrdinalIgnoreCase)) rewritten = null;
        var rewrittenRanking = rewritten is null ? null : await RankAsync(rewritten, sources, scope, ct);
        var ranking = main;
        IReadOnlyList<float>? normalizedVector = null;
        if (normalized is not null && searchOptions.ScriptNormalization == ScriptNormalization.Merge)
        {
            var normalizedRanking = await RankAsync(normalized, sources, scope, ct);
            normalizedVector = normalizedRanking.QueryVector;
            ranking = Merge(ranking, normalizedRanking);
        }
        // Без модели (замер «потолка», вариант «в»): без приветствий, по частям — каждая часть ещё одним списком
        if (searchOptions.SplitQuestion && QuestionSplitter.Split(normalized ?? query) is { } parts)
            foreach (var part in parts)
                ranking = Merge(ranking, await RankAsync(part, sources, scope, ct));
        // Опечатки (S14c): исправленный по словарю вопрос — ещё один список, исходный не заменяется
        var forTypos = normalized ?? query;
        var corrected = searchOptions.UseTypoCorrection && HasCyrillic(forTypos) ? (await TypoCorrectorAsync(ct)).Correct(forTypos) : null;
        if (corrected is not null)
        {
            var correctedRanking = await RankAsync(corrected, sources, scope, ct);
            // Для темы и права земель — вектор самого исправленного текста (транслит и опечатки)
            normalizedVector = correctedRanking.QueryVector ?? normalizedVector;
            ranking = Merge(ranking, correctedRanking);
        }
        // Переписанный вопрос и нормы-кандидаты — после всех списков по исходному вопросу (S20): Merge считает только места,
        // и каждое следующее объединение с весом 1 (транслит, опечатки) уравнивало накопленный список с новым — вес 3
        // «размывался» (o4-9: модель назвала все три нужные нормы, а на странице их не было в первых 20)
        if (rewrittenRanking is not null) ranking = Merge(ranking, rewrittenRanking, searchOptions.RewriteWeight);
        // Нормы-кандидаты модели (вариант «Norms»): каждая проверяется по базе — несуществующие выброшены; найденные — ещё
        // один список с тем же весом, что переписанный вопрос (не как прямая ссылка: модель может ошибиться)
        // Защита (решение владельца 07.11.2026, S21): поднимается только норма, которую и поиск по смыслу считает достаточно
        // близкой к вопросу (абзац или паспорт, по исходному или исправленному тексту); остальные — с 6-го места, ниже пятёрки
        var claimed = 0;
        var candidateIds = new List<int>();
        var candidateDistances = new Dictionary<int, double>();
        var farIds = new List<int>();
        // Только поиск по всем законам (страница сайта): консультация ищет по ядру (S10), норма модели могла бы оказаться вне него
        if (rewrite is { Norms: { } normsText } && scope == SearchScope.AllLaws)
        {
            claimed = ReferenceExtractor.Extract(normsText).Count(r => r.LawAbbreviation is not null);
            candidateIds = await CitedNormsAsync(normsText, ct);
            candidateDistances = await CandidateDistancesAsync(candidateIds, [main.QueryVector, normalizedVector], ct);
            var close = candidateIds.Where(id => candidateDistances.TryGetValue(id, out var d) && d <= searchOptions.CandidateMaxDistance).ToList();
            farIds = [.. candidateIds.Except(close)];
            if (close.Count > 0)
                ranking = Merge(ranking, new Ranking([.. close.Select(id => (id, new Candidate()))], [], false), searchOptions.RewriteWeight);
        }
        // Бытовые слова → термин закона (S16c): немецкие термины словаря, найденные в вопросе («алименты» → Unterhalt),
        // — ещё один список поиска, как переписанный вопрос, но без модели и без передачи данных
        var expansion = searchOptions.UseSynonyms && searchOptions.DictionaryExpansion && rewritten is null
            ? ExpansionQuery(SynonymMatcher.Match(corrected ?? query, await synonyms.GetAsync(db, ct)))
            : null;
        if (expansion is not null) ranking = Merge(ranking, await RankAsync(expansion, sources, scope, ct), searchOptions.DictionaryExpansionWeight);
        if (scope == SearchScope.AllLaws && searchOptions.LawImportanceWeight > 0)
            ranking = await WeighByLawImportanceAsync(ranking, ct);
        // Только поиск по всем законам (страница сайта); консультация по ядру (S10) не меняется
        if (scope == SearchScope.AllLaws && searchOptions.WithinLawWindow > 0)
            ranking = await ReorderWithinLawAsync(ranking, searchOptions.WithinLawWindow, ct);

        var top = searchOptions.MainLawsBlock != MainLawsBlock.Off && scope == SearchScope.AllLaws
            ? await MainLawsFirstAsync(ranking.Ordered, limit, ct)
            : ranking.Ordered.Take(limit).ToList();
        if (farIds.Count > 0)
        {
            var byId = top.ToDictionary(t => t.NormId, t => t.Candidate);
            top = [.. PlaceFarCandidates([.. top.Select(t => t.NormId)], farIds, searchOptions.FarCandidatePosition, limit)
                .Select(id => (id, byId.GetValueOrDefault(id) ?? new Candidate { Distance = candidateDistances.GetValueOrDefault(id) }))];
        }

        // Словарь синонимов: нормы терминов добавляются после найденного, найденное не вытесняется.
        // Слова ищутся и в переписанном запросе («Mietkaution», «Schwarzfahren»), но подсказка на странице
        // и пояснение для модели — только по словам, которые написал сам человек.
        var dictionary = searchOptions.UseSynonyms ? await synonyms.GetAsync(db, ct) : [];
        var matches = searchOptions.UseSynonyms ? SynonymMatcher.Match(query, dictionary) : [];
        var rewriteMatches = searchOptions.UseSynonyms && rewritten is not null ? SynonymMatcher.Match(rewritten, dictionary) : [];
        var correctedMatches = searchOptions.UseSynonyms && (corrected ?? normalized) is { } fixedText ? SynonymMatcher.Match(fixedText, dictionary) : [];
        var dictionaryIds = matches.Concat(rewriteMatches).Concat(correctedMatches).SelectMany(m => m.NormIds).Distinct().ToList();
        var foundIds = top.Select(t => t.NormId).ToHashSet();
        var synonymIds = dictionaryIds.Where(id => !foundIds.Contains(id)).Take(searchOptions.MaxSynonymNorms).ToList();
        foreach (var id in synonymIds) top.Add((id, new Candidate { BySynonym = true }));

        var hits = await BuildHitsAsync(top, ranking.Subsections, ct);
        return new SearchResult(query, hits, ranking.MeaningUsed, matches, rewritten, dictionaryIds, Closeness(main),
            rewrittenRanking is null ? null : Closeness(rewrittenRanking), notLegal, main.QueryVector)
        {
            NormCandidatesClaimed = claimed,
            NormCandidates = candidateIds,
            NormCandidatesFar = farIds,
            NormCandidatesText = rewrite?.Norms,
            NormalizedQueryEmbedding = normalizedVector,
        };
    }

    /// <summary>
    /// Нормы модели, далёкие от вопроса (S21), — сразу после первых <paramref name="position"/> − 1 мест, в порядке модели.
    /// Норма, которая и без того в первых местах (нашлась обычным поиском), остаётся на своём месте.
    /// </summary>
    public static List<int> PlaceFarCandidates(IReadOnlyList<int> top, IReadOnlyList<int> far, int position, int limit)
    {
        var head = Math.Max(0, position - 1);
        var keep = top.Take(head).ToHashSet();
        var moving = far.Where(id => !keep.Contains(id)).Distinct().ToList();
        var rest = top.Where(id => !moving.Contains(id)).ToList();
        rest.InsertRange(Math.Min(head, rest.Count), moving);
        return [.. rest.Take(limit)];
    }

    /// <summary>
    /// Близость норм модели к вопросу (S21): наименьшее косинусное расстояние по абзацам действующей редакции и по русскому
    /// паспорту — до каждого из векторов (исходный вопрос, исправленный транслит и опечатки). Норм не больше пяти — точный
    /// перебор их абзацев, без индекса.
    /// </summary>
    private async Task<Dictionary<int, double>> CandidateDistancesAsync(List<int> normIds, IEnumerable<IReadOnlyList<float>?> vectors,
        CancellationToken ct)
    {
        var result = new Dictionary<int, double>();
        if (normIds.Count == 0) return result;
        var ids = normIds.ToArray();
        foreach (var v in vectors)
        {
            if (v is null || v.Count == 0) continue;
            var vector = new Vector(v.ToArray());
            var rows = await db.Database.SqlQuery<CandidateDistanceRow>($"""
                SELECT x."NormId", MIN(x."Distance") AS "Distance" FROM (
                    SELECT v."NormId", (e."Embedding" <=> {vector})::float8 AS "Distance"
                    FROM "SubsectionEmbeddings" e
                    JOIN "Subsections" s ON s."Id" = e."SubsectionId"
                    JOIN "NormVersions" v ON v."Id" = s."NormVersionId" AND v."ValidTo" IS NULL
                    WHERE e."Model" = {embeddings.Model} AND v."NormId" = ANY({ids})
                    UNION ALL
                    SELECT t."NormId", (t."Embedding" <=> {vector})::float8
                    FROM "TranslatedNormTitles" t
                    WHERE t."LanguageCode" = {TranslatedLanguage} AND t."Model" = {embeddings.Model} AND t."NormId" = ANY({ids})
                ) x
                GROUP BY x."NormId"
                """).ToListAsync(ct);
            foreach (var r in rows)
                result[r.NormId] = result.TryGetValue(r.NormId, out var d) ? Math.Min(d, r.Distance) : r.Distance;
        }
        return result;
    }

    private sealed class CandidateDistanceRow
    {
        public int NormId { get; set; }
        public double Distance { get; set; }
    }

    /// <summary>Запрос из немецких терминов словаря, найденных в вопросе (S16c); null — ничего не найдено.</summary>
    public static string? ExpansionQuery(IReadOnlyList<SynonymMatch> matches)
    {
        var terms = matches.Select(m => m.Term).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return terms.Count == 0 ? null : string.Join(", ", terms);
    }

    /// <summary>Среднее расстояние пяти ближайших по смыслу норм до запроса (S13); null — по смыслу ничего не нашлось.</summary>
    private static double? Closeness(Ranking ranking)
    {
        var nearest = ranking.Ordered.Where(x => x.Candidate.ByMeaning).Select(x => x.Candidate.Distance).Order().Take(5).ToList();
        return nearest.Count == 0 ? null : nearest.Average();
    }

    /// <summary>Переписывать ли запрос: не прямая ссылка на норму и не одно слово.</summary>
    public static bool ShouldRewrite(string query)
    {
        if (ReferenceExtractor.Extract(query).Any(r => r.LawAbbreviation is not null)) return false;
        return query.Split((char[])[' ', '\t', '\n', ',', '.', '?', '!'], StringSplitOptions.RemoveEmptyEntries).Length >= 2;
    }

    private sealed record SubsectionRow(long Id, string? Number, string Text, int NormId);

    private sealed record Ranking(List<(int NormId, Candidate Candidate)> Ordered, Dictionary<long, SubsectionRow> Subsections, bool MeaningUsed,
        float[]? QueryVector = null);

    /// <summary>
    /// Объединение двух списков (исходный и переписанный запрос): 1 / (60 + место) из каждого. Фрагмент текста —
    /// из исходного запроса, если норма нашлась по нему.
    /// </summary>
    private static Ranking Merge(Ranking a, Ranking b, double weightB = 1.0)
    {
        var merged = new Dictionary<int, Candidate>();
        foreach (var list in new[] { a.Ordered, b.Ordered })
        {
            var rank = 0;
            foreach (var (normId, c) in list)
            {
                if (!merged.TryGetValue(normId, out var m))
                    merged[normId] = m = new Candidate { SubsectionId = c.SubsectionId, Headline = c.Headline };
                m.Score += (ReferenceEquals(list, b.Ordered) ? weightB : 1.0) / (RrfK + ++rank) + (c.ByCitation ? 1.0 : 0);
                m.ByText |= c.ByText;
                m.ByMeaning |= c.ByMeaning;
                m.ByCitation |= c.ByCitation;
                // Расстояние — только до исходного вопроса: переписанный («keine rechtliche Fragestellung» на рецепт
                // штруделя) бывает «близок» к случайным нормам (подсказки при отказе, C10)
                if (ReferenceEquals(list, a.Ordered)) m.Distance = c.Distance;
            }
        }
        var subsections = new Dictionary<long, SubsectionRow>(a.Subsections);
        foreach (var (id, row) in b.Subsections) subsections.TryAdd(id, row);
        var ordered = merged.OrderByDescending(x => x.Value.Score).Select(x => (x.Key, x.Value)).ToList();
        return new Ranking(ordered, subsections, a.MeaningUsed || b.MeaningUsed, a.QueryVector ?? b.QueryVector);
    }

    /// <summary>
    /// Поиск по всем законам: оценка нормы × <see cref="LawImportance.Factor"/> её закона (решение S11) — нормы законов,
    /// на которые ссылаются сотни других (BGB, ZPO), встают выше похожих норм узких законов и постановлений.
    /// </summary>
    private async Task<Ranking> WeighByLawImportanceAsync(Ranking ranking, CancellationToken ct)
    {
        var normIds = ranking.Ordered.Select(x => x.NormId).ToList();
        var counts = await db.Norms.AsNoTracking()
            .Where(n => normIds.Contains(n.Id))
            .Select(n => new { n.Id, n.Law.CitingLawCount })
            .ToDictionaryAsync(n => n.Id, n => n.CitingLawCount, ct);
        var weight = searchOptions.LawImportanceWeight;
        var ordered = ranking.Ordered
            .Select((x, i) => (x.NormId, x.Candidate, Score: x.Candidate.Score * LawImportance.Factor(counts.GetValueOrDefault(x.NormId), weight), Index: i))
            .OrderByDescending(x => x.Score).ThenBy(x => x.Index)
            .Select(x => (x.NormId, x.Candidate))
            .ToList();
        return ranking with { Ordered = ordered };
    }

    /// <summary>
    /// Порядок норм внутри одного закона — по близости абзаца к вопросу (S16b, предложение 2; решение владельца 06.11.2026):
    /// в первых <paramref name="window"/> местах каждый закон сохраняет свои места, но его нормы на этих местах идут по
    /// расстоянию ближайшего абзаца (найденные только по словам — после найденных по смыслу). Порядок законов не меняется.
    /// Повод: k-9 — § 81 AufenthG по смыслу 3-я среди всех норм, а на странице 6-я после других норм AufenthG.
    /// </summary>
    private async Task<Ranking> ReorderWithinLawAsync(Ranking ranking, int window, CancellationToken ct)
    {
        var head = ranking.Ordered.Take(window).ToList();
        var ids = head.Select(x => x.NormId).ToList();
        var lawOf = await db.Norms.AsNoTracking().Where(n => ids.Contains(n.Id))
            .Select(n => new { n.Id, n.LawId }).ToDictionaryAsync(n => n.Id, n => n.LawId, ct);
        var reordered = ReorderWithinLaw(head.Select(x => (x.NormId, lawOf.GetValueOrDefault(x.NormId), x.Candidate.Distance, x.Candidate.ByCitation)).ToList(),
            searchOptions.WithinLawMinGap);
        var byId = head.ToDictionary(x => x.NormId);
        return ranking with { Ordered = [.. reordered.Select(id => byId[id]), .. ranking.Ordered.Skip(window)] };
    }

    /// <summary>
    /// Чистая часть <see cref="ReorderWithinLawAsync"/> (для теста): места закона сохраняются, внутри — по расстоянию;
    /// прямая ссылка («§ 573 BGB») остаётся на своём месте.
    /// </summary>
    /// <param name="minGap">Норма поднимается над другой нормой того же закона, только если ближе к вопросу хотя бы на
    /// столько (расстояния внутри закона часто почти равны — 0,400 и 0,402; тогда остаётся прежний порядок).</param>
    public static IReadOnlyList<int> ReorderWithinLaw(IReadOnlyList<(int NormId, int LawId, double? Distance, bool ByCitation)> items,
        double minGap = 0)
    {
        var result = items.Select(x => x.NormId).ToArray();
        foreach (var law in items.Where(x => !x.ByCitation).GroupBy(x => x.LawId))
        {
            var slots = items.Select((x, i) => (x, i)).Where(p => p.x.LawId == law.Key && !p.x.ByCitation).Select(p => p.i).ToList();
            // Устойчивая вставка: норма обгоняет соседа выше, только если ближе на minGap и больше
            var sorted = new List<(int NormId, double Distance)>();
            foreach (var x in law)
            {
                var d = x.Distance ?? double.MaxValue;
                var pos = sorted.Count;
                while (pos > 0 && d < sorted[pos - 1].Distance - minGap) pos--;
                sorted.Insert(pos, (x.NormId, d));
            }
            for (var k = 0; k < slots.Count; k++) result[slots[k]] = sorted[k].NormId;
        }
        return result;
    }

    /// <summary>
    /// Нормы главных законов блоком сверху (<see cref="SearchOptions.MainLawsBlock"/>): внутри блока и после него — порядок
    /// поиска. WithinPage — переставляются только первые <paramref name="limit"/>; AllCandidates — все найденные.
    /// </summary>
    private async Task<List<(int NormId, Candidate Candidate)>> MainLawsFirstAsync(
        List<(int NormId, Candidate Candidate)> ordered, int limit, CancellationToken ct)
    {
        var main = Gii.LawCatalog.MainLaws.ToArray();
        var pool = searchOptions.MainLawsBlock == MainLawsBlock.WithinPage ? ordered.Take(limit).ToList() : ordered;
        var ids = pool.Select(x => x.NormId).ToList();
        var mainNorms = (await db.Norms.AsNoTracking()
            .Where(n => ids.Contains(n.Id) && main.Contains(n.Law.Slug))
            .Select(n => n.Id)
            .ToListAsync(ct)).ToHashSet();
        return pool.Where(x => mainNorms.Contains(x.NormId))
            .Concat(pool.Where(x => !mainNorms.Contains(x.NormId)))
            .Take(limit)
            .ToList();
    }

    /// <summary>Нормы по одному запросу, по убыванию оценки (RRF списков по словам, по смыслу, заголовков, ссылок).</summary>
    private async Task<Ranking> RankAsync(string query, SearchSources sources, SearchScope scope, CancellationToken ct)
    {
        var coreOnly = scope == SearchScope.ConsultationCore;
        // По словам — только немецкий запрос или короткий (номер, термин): иначе английские и турецкие
        // слова ("the", "is") совпадают с огромными абзацами и вытесняют найденное по смыслу
        var useText = sources.HasFlag(SearchSources.Text) && UseTextSearch(query);
        var text = useText ? await TextSearchAsync(query, coreOnly, ct) : [];
        var titles = useText ? await TitleSearchAsync(query, coreOnly, ct) : [];
        var (meaning, meaningUsed, queryVector) = sources.HasFlag(SearchSources.Meaning) ? await MeaningSearchAsync(query, coreOnly, ct) : ([], false, null);
        // Паспорта норм на русском (S14a): тот же вектор вопроса — второго обращения к модели нет
        var cyrillic = HasCyrillic(query) && searchOptions.UseTranslatedTitles;
        var translatedMeaning = cyrillic && queryVector is not null ? await TranslatedMeaningAsync(queryVector, coreOnly, ct) : [];
        var translatedText = cyrillic && sources.HasFlag(SearchSources.Text) ? await TranslatedTextAsync(query, coreOnly, ct) : [];
        var cited = sources.HasFlag(SearchSources.Citation) ? await CitedNormsAsync(query, ct) : [];

        // Абзац → норма
        var subsectionIds = text.Select(t => t.SubsectionId).Concat(meaning.Select(m => m.SubsectionId)).Distinct().ToList();
        var subsections = await db.Subsections.AsNoTracking()
            .Where(s => subsectionIds.Contains(s.Id))
            .Select(s => new SubsectionRow(s.Id, s.Number, s.Text, s.NormVersion.NormId))
            .ToDictionaryAsync(s => s.Id, ct);

        var scores = new Dictionary<int, Candidate>();
        Candidate For(int normId) => scores.TryGetValue(normId, out var c) ? c : scores[normId] = new Candidate();

        var rank = 0;
        foreach (var hit in text)
        {
            if (!subsections.TryGetValue(hit.SubsectionId, out var s)) continue;
            var c = For(s.NormId);
            if (c.ByText) continue;
            c.ByText = true;
            c.Score += TextWeight / (RrfK + ++rank);
            c.SubsectionId = hit.SubsectionId;
            c.Headline = hit.Headline;
        }

        rank = 0;
        foreach (var row in meaning)
        {
            if (!subsections.TryGetValue(row.SubsectionId, out var s)) continue;
            var c = For(s.NormId);
            if (c.ByMeaning) continue;
            c.ByMeaning = true;
            c.Distance = row.Distance; // список упорядочен по расстоянию — первый абзац нормы самый близкий
            c.Score += MeaningWeight / (RrfK + ++rank);
            c.SubsectionId ??= row.SubsectionId;
        }

        // Заголовок нормы ("Mord", "Diebstahl", "Ordentliche Kündigung des Vermieters") — отдельный список
        rank = 0;
        foreach (var normId in titles)
        {
            var c = For(normId);
            c.ByText = true;
            c.Score += TitleWeight / (RrfK + ++rank);
        }

        rank = 0;
        foreach (var normId in translatedMeaning)
        {
            var c = For(normId);
            c.Score += searchOptions.TranslatedMeaningWeight / (RrfK + ++rank);
        }
        rank = 0;
        foreach (var normId in translatedText)
        {
            var c = For(normId);
            c.Score += searchOptions.TranslatedTextWeight / (RrfK + ++rank);
        }

        foreach (var normId in cited)
        {
            var c = For(normId);
            c.ByCitation = true;
            c.Score += 1.0; // прямая ссылка важнее любого совпадения
        }

        var ordered = scores.OrderByDescending(s => s.Value.Score).Select(s => (s.Key, s.Value)).ToList();
        return new Ranking(ordered, subsections, meaningUsed, queryVector?.ToArray());
    }

    private async Task<List<SearchHit>> BuildHitsAsync(List<(int NormId, Candidate Candidate)> top,
        Dictionary<long, SubsectionRow> subsections, CancellationToken ct)
    {
        var normIds = top.Select(t => t.NormId).ToList();
        var norms = await db.Norms.AsNoTracking()
            .Where(n => normIds.Contains(n.Id))
            .Select(n => new
            {
                n.Id, n.Designation, n.Title, n.Number, n.SourceId,
                n.Law.Slug, n.Law.Abbreviation, n.Law.OfficialAbbreviation, LawTitle = n.Law.Title,
            })
            .ToDictionaryAsync(n => n.Id, ct);

        // Первый абзац действующей редакции — отдельным запросом: внутри запроса норм EF нумеровал все
        // 280 тыс. абзацев базы и лишь потом брал нужные (~90 мс на каждый поиск); здесь отбор — до нумерации
        var firstSubsections = await db.Subsections.AsNoTracking()
            .Where(s => normIds.Contains(s.NormVersion.NormId) && s.NormVersion.ValidTo == null)
            .GroupBy(s => s.NormVersion.NormId)
            .Select(g => g.OrderBy(s => s.Order).Select(s => new { NormId = g.Key, s.Id, s.Number, s.Text }).First())
            .ToDictionaryAsync(s => s.NormId, ct);

        var hits = new List<SearchHit>();
        foreach (var (normId, c) in top)
        {
            if (!norms.TryGetValue(normId, out var n)) continue;

            string? subsectionNumber;
            string snippet;
            if (c.SubsectionId is { } sid && subsections.TryGetValue(sid, out var s))
            {
                subsectionNumber = s.Number;
                snippet = c.Headline is { } headline ? HighlightHtml(headline) : PlainSnippetHtml(s.Text);
            }
            else
            {
                var first = firstSubsections.GetValueOrDefault(normId);
                subsectionNumber = first?.Number;
                snippet = PlainSnippetHtml(first?.Text ?? "");
            }

            hits.Add(new SearchHit(
                n.Slug,
                LawNames.DisplayAbbreviation(n.OfficialAbbreviation, n.Abbreviation),
                LawNames.DisplayTitle(n.LawTitle),
                n.Designation,
                n.Title,
                n.Number ?? n.SourceId,
                subsectionNumber,
                snippet,
                c.ByText, c.ByMeaning, c.ByCitation, normId, c.BySynonym, c.Distance, MainLawSlugs.Contains(n.Slug)));
        }
        return hits;
    }

    // ---------- По словам ----------

    private sealed class TextRow
    {
        public long SubsectionId { get; set; }
        public string Headline { get; set; } = "";
    }

    /// <summary>
    /// Слова вопроса — через «ИЛИ» (plainto_tsquery соединяет их через «И», а вопрос обычной речью
    /// почти никогда не содержит всех своих слов в одном абзаце). Чем больше слов совпало и чем ближе
    /// они друг к другу, тем выше ts_rank_cd.
    /// </summary>
    /// <param name="coreOnly">Только законы ядра консультации. Параметр, а не другой текст запроса: PostgreSQL
    /// планирует запрос с его значением и при false убирает условие целиком.</param>
    /// <remarks>Фрагмент с подсветкой (ts_headline, дорогой на длинных абзацах) — только для отобранных
    /// <see cref="CandidateLimit"/>, а не для всех совпадений. Остаётся дорогим, если среди отобранных огромные
    /// приложения: «§ 573 BGB» — ~0,13 с из-за абзацев до 210 тыс. знаков (known-issues).</remarks>
    private async Task<List<TextRow>> TextSearchAsync(string query, bool coreOnly, CancellationToken ct)
    {
        var headlineOptions = $"StartSel={MarkStart}, StopSel={MarkEnd}, MaxWords=35, MinWords=12, MaxFragments=2, FragmentDelimiter=\" … \"";
        return await db.Database.SqlQuery<TextRow>($"""
            WITH q AS (SELECT replace(plainto_tsquery('german', {query})::text, '&', '|')::tsquery AS query),
            top AS (
                SELECT s."Id", s."Text", ts_rank_cd(s."SearchVector", q.query, 1) AS rank
                FROM "Subsections" s
                JOIN "NormVersions" v ON v."Id" = s."NormVersionId" AND v."ValidTo" IS NULL
                CROSS JOIN q
                WHERE s."SearchVector" @@ q.query
                  AND (NOT {coreOnly} OR EXISTS (SELECT 1 FROM "Norms" n JOIN "Laws" l ON l."Id" = n."LawId"
                                                 WHERE n."Id" = v."NormId" AND l."IsConsultationEnabled"))
                -- 1: поправка на длину абзаца (огромные таблицы иначе совпадают со всем)
                ORDER BY rank DESC, s."Id"
                LIMIT {CandidateLimit})
            SELECT top."Id" AS "SubsectionId",
                   ts_headline('german', top."Text", q.query, {headlineOptions}) AS "Headline"
            FROM top CROSS JOIN q
            ORDER BY top.rank DESC, top."Id"
            """).ToListAsync(ct);
    }

    /// <summary>
    /// Нормы, в заголовке которых есть слова вопроса (по-немецки, через «ИЛИ»). Выражение
    /// <c>to_tsvector('german', coalesce("Title", ''))</c> — то же, что в индексе IX_Norms_Title, иначе он не используется.
    /// </summary>
    private async Task<List<int>> TitleSearchAsync(string query, bool coreOnly, CancellationToken ct) =>
        await db.Database.SqlQuery<int>($"""
            WITH q AS (SELECT replace(plainto_tsquery('german', {query})::text, '&', '|')::tsquery AS query)
            SELECT n."Id" AS "Value"
            FROM "Norms" n
            CROSS JOIN q
            WHERE n."Title" IS NOT NULL
              AND to_tsvector('german', coalesce(n."Title", '')) @@ q.query
              AND EXISTS (SELECT 1 FROM "NormVersions" v WHERE v."NormId" = n."Id" AND v."ValidTo" IS NULL AND NOT v."IsRepealed")
              AND (NOT {coreOnly} OR EXISTS (SELECT 1 FROM "Laws" l WHERE l."Id" = n."LawId" AND l."IsConsultationEnabled"))
            -- 2: делить на длину заголовка — "Diebstahl" выше, чем "Diebstahl mit Waffen; Bandendiebstahl; …"
            ORDER BY ts_rank(to_tsvector('german', coalesce(n."Title", '')), q.query, 2) DESC, n."Id"
            LIMIT {CandidateLimit}
            """).ToListAsync(ct);

    // ---------- По смыслу ----------

    private sealed class MeaningRow
    {
        public long SubsectionId { get; set; }
        public double Distance { get; set; }
    }

    private async Task<(List<MeaningRow> Rows, bool Used, Vector? QueryVector)> MeaningSearchAsync(string query, bool coreOnly, CancellationToken ct)
    {
        if (!options.Enabled || DateTimeOffset.UtcNow < _meaningUnavailableUntil) return ([], false, null);

        float[] vector;
        try
        {
            vector = (await embeddings.EmbedAsync([query], ct))[0];
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or InvalidOperationException
                                   && !ct.IsCancellationRequested)
        {
            // Без Ollama сайт продолжает работать: остаётся поиск по словам. Минуту не пробуем снова,
            // чтобы каждый поиск не ждал отказа в соединении.
            _meaningUnavailableUntil = DateTimeOffset.UtcNow.AddMinutes(1);
            // Только тип ошибки: в сообщении Ollama может оказаться часть текста запроса (проверка безопасности 08.11.2026)
            logger.LogWarning("Смысловой поиск недоступен на минуту: {Error}", ex.GetType().Name);
            return ([], false, null);
        }

        var queryVector = new Vector(vector);
        var ids = coreOnly ? await NearestInCoreAsync(queryVector, ct) : await NearestInAllLawsAsync(queryVector, ct);
        return (ids, true, queryVector);
    }

    private static TypoCorrector? _typoCorrector;
    private static DateTimeOffset _typoCorrectorBuilt;
    private static readonly SemaphoreSlim TypoLock = new(1, 1);

    /// <summary>
    /// Словарь для опечаток (S14c): слова русских переводов заголовков и словаря синонимов; строится из базы один раз и
    /// обновляется раз в 6 часов (после ежедневного импорта появляются новые переводы).
    /// </summary>
    private async Task<TypoCorrector> TypoCorrectorAsync(CancellationToken ct)
    {
        if (_typoCorrector is { } ready && DateTimeOffset.UtcNow - _typoCorrectorBuilt < TimeSpan.FromHours(6)) return ready;
        await TypoLock.WaitAsync(ct);
        try
        {
            if (_typoCorrector is { } again && DateTimeOffset.UtcNow - _typoCorrectorBuilt < TimeSpan.FromHours(6)) return again;
            var texts = await db.TitleTranslations.AsNoTracking().Where(t => t.LanguageCode == TranslatedLanguage)
                .Select(t => t.Text).ToListAsync(ct);
            var dictionary = await synonyms.GetAsync(db, ct);
            var aliases = dictionary.Where(e => e.LanguageCode is "ru" or "uk").Select(e => e.Alias).ToList();
            var words = TypoCorrector.CountWords(texts.Concat(aliases.Select(a => a.TrimEnd('*'))));
            var stems = aliases.Where(a => a.EndsWith('*')).Select(a => a.TrimEnd('*').Trim()).Where(a => !a.Contains(' '));
            _typoCorrector = new TypoCorrector(words, stems);
            _typoCorrectorBuilt = DateTimeOffset.UtcNow;
            return _typoCorrector;
        }
        finally { TypoLock.Release(); }
    }

    private static bool HasCyrillic(string query) => query.Any(ch => ch is >= '\u0400' and <= '\u04FF');

    /// <summary>
    /// Нормы, «паспорт» которых на русском (<see cref="TranslatedNormTitle"/>) ближе всего по смыслу к вопросу (S14a).
    /// Индекс HNSW с продолжением поиска, пока не наберётся <see cref="CandidateLimit"/> строк нужного языка (и ядра).
    /// </summary>
    private async Task<List<int>> TranslatedMeaningAsync(Vector queryVector, bool coreOnly, CancellationToken ct)
    {
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var efSearch = Math.Clamp(options.EfSearch, 1, 1000).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await db.Database.ExecuteSqlAsync(
            $"SELECT set_config('hnsw.ef_search', {efSearch}, true), set_config('hnsw.iterative_scan', 'strict_order', true)", ct);
        var ids = await db.Database.SqlQuery<int>($"""
            SELECT t."NormId" AS "Value"
            FROM "TranslatedNormTitles" t
            WHERE t."LanguageCode" = {TranslatedLanguage} AND t."Model" = {embeddings.Model}
              AND (NOT {coreOnly} OR EXISTS (SELECT 1 FROM "Norms" n JOIN "Laws" l ON l."Id" = n."LawId"
                                             WHERE n."Id" = t."NormId" AND l."IsConsultationEnabled"))
            ORDER BY t."Embedding" <=> {queryVector}
            LIMIT {CandidateLimit}
            """).ToListAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return ids;
    }

    /// <summary>Нормы, в «паспорте» которых есть слова вопроса (русский словарь PostgreSQL, через «ИЛИ»; S14a).</summary>
    private async Task<List<int>> TranslatedTextAsync(string query, bool coreOnly, CancellationToken ct) =>
        await db.Database.SqlQuery<int>($"""
            WITH q AS (SELECT replace(plainto_tsquery('russian', {query})::text, '&', '|')::tsquery AS query)
            SELECT t."NormId" AS "Value"
            FROM "TranslatedNormTitles" t
            CROSS JOIN q
            WHERE t."LanguageCode" = {TranslatedLanguage} AND t."SearchVector" @@ q.query
              AND (NOT {coreOnly} OR EXISTS (SELECT 1 FROM "Norms" n JOIN "Laws" l ON l."Id" = n."LawId"
                                             WHERE n."Id" = t."NormId" AND l."IsConsultationEnabled"))
            ORDER BY ts_rank(t."SearchVector", q.query, 2) DESC, t."NormId"
            LIMIT {CandidateLimit}
            """).ToListAsync(ct);

    /// <summary>
    /// Ядро консультации (~18 тыс. векторов) — точный перебор: база сначала отбирает абзацы законов ядра,
    /// затем считает расстояния только для них (~0,1 с). "+ 0" не даёт взять индекс HNSW: он шёл бы по всем
    /// 280 тыс. векторам и отбрасывал 94 % найденного.
    /// </summary>
    private async Task<List<MeaningRow>> NearestInCoreAsync(Vector queryVector, CancellationToken ct) =>
        await db.Database.SqlQuery<MeaningRow>($"""
            SELECT e."SubsectionId", (e."Embedding" <=> {queryVector})::float8 AS "Distance"
            FROM "SubsectionEmbeddings" e
            JOIN "Subsections" s ON s."Id" = e."SubsectionId"
            JOIN "NormVersions" v ON v."Id" = s."NormVersionId" AND v."ValidTo" IS NULL
            JOIN "Norms" n ON n."Id" = v."NormId"
            JOIN "Laws" l ON l."Id" = n."LawId" AND l."IsConsultationEnabled"
            WHERE e."Model" = {embeddings.Model}
            ORDER BY (e."Embedding" <=> {queryVector}) + 0
            LIMIT {CandidateLimit}
            """).ToListAsync(ct);

    /// <summary>
    /// Все законы (~280 тыс. векторов) — индекс HNSW (решение S3a): точный перебор занимал ~1 с.
    /// <c>hnsw.ef_search</c> — точность (<see cref="EmbeddingOptions.EfSearch"/>); <c>iterative_scan = strict_order</c> —
    /// индекс продолжает поиск, пока не наберётся <see cref="CandidateLimit"/> абзацев действующих редакций
    /// (без него он отдаёт не больше ef_search строк до фильтра), порядок — строго по расстоянию.
    /// Настройки — <c>set_config(…, true)</c>: только до конца своей транзакции.
    /// </summary>
    private async Task<List<MeaningRow>> NearestInAllLawsAsync(Vector queryVector, CancellationToken ct)
    {
        await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var efSearch = Math.Clamp(options.EfSearch, 1, 1000).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await db.Database.ExecuteSqlAsync(
            $"SELECT set_config('hnsw.ef_search', {efSearch}, true), set_config('hnsw.iterative_scan', 'strict_order', true)", ct);
        var ids = await db.Database.SqlQuery<MeaningRow>($"""
            SELECT e."SubsectionId", (e."Embedding" <=> {queryVector})::float8 AS "Distance"
            FROM "SubsectionEmbeddings" e
            JOIN "Subsections" s ON s."Id" = e."SubsectionId"
            JOIN "NormVersions" v ON v."Id" = s."NormVersionId" AND v."ValidTo" IS NULL
            WHERE e."Model" = {embeddings.Model}
            ORDER BY e."Embedding" <=> {queryVector}
            LIMIT {CandidateLimit}
            """).ToListAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return ids;
    }

    // ---------- Прямая ссылка ----------

    /// <summary>"§ 573 BGB", "Art. 1 GG", "§ 27 SGB XII" в запросе — сразу эта норма.</summary>
    private async Task<List<int>> CitedNormsAsync(string query, CancellationToken ct)
    {
        var references = ReferenceExtractor.Extract(query).Where(r => r.LawAbbreviation is not null).ToList();
        if (references.Count == 0) return [];

        var laws = await db.Laws.AsNoTracking()
            .Select(l => new { l.Id, l.Abbreviation, l.OfficialAbbreviation })
            .ToListAsync(ct);

        var result = new List<int>();
        foreach (var r in references)
        {
            var key = ReferenceExtractor.NormalizeAbbreviation(r.LawAbbreviation!);
            var law = laws.FirstOrDefault(l => ReferenceExtractor.NormalizeAbbreviation(l.Abbreviation) == key
                || (l.OfficialAbbreviation is { } o && ReferenceExtractor.NormalizeAbbreviation(o) == key));
            if (law is null) continue;

            var kind = r.Kind;
            var normId = await db.Norms.AsNoTracking()
                .Where(n => n.LawId == law.Id && n.Number == r.NormNumber && n.Kind == kind
                    && n.Versions.Any(v => v.ValidTo == null))
                .Select(n => (int?)n.Id)
                .FirstOrDefaultAsync(ct);
            if (normId is { } id && !result.Contains(id)) result.Add(id);
        }
        return result;
    }

    private static readonly HashSet<string> GermanFunctionWords =
    [
        "der", "die", "das", "den", "dem", "des", "ein", "eine", "einen", "einem", "einer", "und", "oder",
        "ist", "sind", "wird", "werden", "nicht", "ich", "mit", "von", "bei", "für", "wer", "wie", "was",
        "wann", "wo", "darf", "kann", "muss", "welche", "welcher", "welches", "nach", "auf", "im", "zum",
        "zur", "wenn", "mein", "meine", "mir", "mich", "gilt", "gelten",
    ];

    /// <summary>
    /// Искать ли по словам: запрос из 1–3 слов (номер нормы, термин) или похожий на немецкий
    /// (умляут, ß или немецкое служебное слово). Тексты законов — немецкие.
    /// </summary>
    public static bool UseTextSearch(string query)
    {
        var words = query.ToLowerInvariant()
            .Split((char[])[' ', ',', '.', '?', '!', ';', ':', '(', ')', '"', '\'', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length <= 3) return true;
        // Умляуты есть и в турецком (ö, ü) — считаем их признаком немецкого, только если нет турецких букв
        var turkish = query.IndexOfAny(['ş', 'ğ', 'ı', 'ç', 'Ş', 'Ğ', 'İ', 'Ç']) >= 0;
        if (!turkish && query.IndexOfAny(['ä', 'ö', 'ü', 'ß', 'Ä', 'Ö', 'Ü']) >= 0) return true;
        return words.Any(GermanFunctionWords.Contains);
    }

    // ---------- Фрагменты текста ----------

    /// <summary>Фрагмент из ts_headline: экранируем, найденные слова — в &lt;mark&gt;.</summary>
    public static string HighlightHtml(string headline) =>
        WebUtility.HtmlEncode(headline.ReplaceLineEndings(" "))
            .Replace(MarkStart.ToString(), "<mark>")
            .Replace(MarkEnd.ToString(), "</mark>");

    public static string PlainSnippetHtml(string text, int maxChars = 240)
    {
        var t = text.ReplaceLineEndings(" ");
        if (t.Length > maxChars)
        {
            var cut = t.LastIndexOf(' ', maxChars);
            t = t[..(cut > maxChars / 2 ? cut : maxChars)] + " …";
        }
        return WebUtility.HtmlEncode(t);
    }

    private sealed class Candidate
    {
        public double Score;
        public bool ByText;
        public bool ByMeaning;
        public bool ByCitation;
        public bool BySynonym;
        public long? SubsectionId;
        public double? Distance;
        public string? Headline;
    }
}
