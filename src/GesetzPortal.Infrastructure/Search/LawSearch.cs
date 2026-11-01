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
    bool BySynonym = false)
{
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

/// <param name="MeaningUsed">Смысловой поиск сработал (Ollama доступна).</param>
/// <param name="Synonyms">Слова словаря синонимов, найденные в запросе (их нормы — в конце <paramref name="Hits"/>).</param>
public sealed record SearchResult(string Query, IReadOnlyList<SearchHit> Hits, bool MeaningUsed,
    IReadOnlyList<SynonymMatch>? Synonyms = null)
{
    public IReadOnlyList<SynonymMatch> Terms => Synonyms ?? [];
}

/// <summary>
/// Гибридный поиск по действующим редакциям (решение S2):
/// <list type="number">
/// <item>по словам — немецкий полнотекстовый индекс, слова вопроса через «ИЛИ», ранжирование ts_rank_cd;</item>
/// <item>по смыслу — вектор вопроса (bge-m3) против векторов абзацев (пока только ядро);</item>
/// <item>прямая ссылка в запросе ("§ 573 BGB") — эта норма первой.</item>
/// </list>
/// Списки сводятся к нормам и объединяются методом RRF: 1 / (60 + место) из каждого списка.
/// Если включён словарь синонимов (Q14), нормы найденных в запросе слов словаря добавляются
/// после результатов поиска — не больше <see cref="SearchOptions.MaxSynonymNorms"/>, не вытесняя найденное.
/// </summary>
public sealed class LawSearch(
    GesetzPortalDbContext db,
    IEmbeddingClient embeddings,
    EmbeddingOptions options,
    SearchOptions searchOptions,
    SynonymDictionary synonyms,
    ILogger<LawSearch> logger)
{
    /// <summary>Сколько абзацев брать из каждого списка до объединения.</summary>
    public const int CandidateLimit = 60;

    private const int RrfK = 60;

    // Веса списков в RRF. Поиск по смыслу работает на любом языке и надёжнее всего (замер 01.11.2026:
    // 26 из 30 против 2 из 30 по словам); слова и заголовки — дополнение для немецких запросов.
    private const double MeaningWeight = 1.0;
    private const double TextWeight = 0.5;
    private const double TitleWeight = 0.5;

    /// <summary>До какого времени не обращаться к Ollama после отказа (общий для всех запросов).</summary>
    private static DateTimeOffset _meaningUnavailableUntil;
    // Маркеры найденных слов в ts_headline: символы, которых нет в текстах законов
    private const char MarkStart = '⟦';
    private const char MarkEnd = '⟧';

    public async Task<SearchResult> SearchAsync(string query, int limit, CancellationToken ct,
        SearchSources sources = SearchSources.All)
    {
        query = query.Trim();
        if (query.Length > 500) query = query[..500];
        if (query.Length == 0) return new(query, [], false);

        // По словам — только немецкий запрос или короткий (номер, термин): иначе английские и турецкие
        // слова ("the", "is") совпадают с огромными абзацами и вытесняют найденное по смыслу
        var useText = sources.HasFlag(SearchSources.Text) && UseTextSearch(query);
        var text = useText ? await TextSearchAsync(query, ct) : [];
        var titles = useText ? await TitleSearchAsync(query, ct) : [];
        var (meaning, meaningUsed) = sources.HasFlag(SearchSources.Meaning) ? await MeaningSearchAsync(query, ct) : ([], false);
        var cited = sources.HasFlag(SearchSources.Citation) ? await CitedNormsAsync(query, ct) : [];

        // Абзац → норма
        var subsectionIds = text.Select(t => t.SubsectionId).Concat(meaning).Distinct().ToList();
        var subsections = await db.Subsections.AsNoTracking()
            .Where(s => subsectionIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Number, s.Text, s.NormVersion.NormId })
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
        foreach (var id in meaning)
        {
            if (!subsections.TryGetValue(id, out var s)) continue;
            var c = For(s.NormId);
            if (c.ByMeaning) continue;
            c.ByMeaning = true;
            c.Score += MeaningWeight / (RrfK + ++rank);
            c.SubsectionId ??= id;
        }

        // Заголовок нормы ("Mord", "Diebstahl", "Ordentliche Kündigung des Vermieters") — отдельный список
        rank = 0;
        foreach (var normId in titles)
        {
            var c = For(normId);
            c.ByText = true;
            c.Score += TitleWeight / (RrfK + ++rank);
        }

        foreach (var normId in cited)
        {
            var c = For(normId);
            c.ByCitation = true;
            c.Score += 1.0; // прямая ссылка важнее любого совпадения
        }

        var top = scores.OrderByDescending(s => s.Value.Score).Take(limit).ToList();

        // Словарь синонимов: нормы терминов добавляются после найденного, найденное не вытесняется
        var matches = searchOptions.UseSynonyms
            ? SynonymMatcher.Match(query, await synonyms.GetAsync(db, ct))
            : [];
        var foundIds = top.Select(t => t.Key).ToHashSet();
        var synonymIds = matches.SelectMany(m => m.NormIds).Distinct()
            .Where(id => !foundIds.Contains(id)).Take(searchOptions.MaxSynonymNorms).ToList();
        foreach (var id in synonymIds) top.Add(new(id, new Candidate { BySynonym = true }));

        var normIds = top.Select(t => t.Key).ToList();
        var norms = await db.Norms.AsNoTracking()
            .Where(n => normIds.Contains(n.Id))
            .Select(n => new
            {
                n.Id, n.Designation, n.Title, n.Number, n.SourceId,
                n.Law.Slug, n.Law.Abbreviation, n.Law.OfficialAbbreviation, LawTitle = n.Law.Title,
                FirstSubsection = n.Versions.Where(v => v.ValidTo == null)
                    .SelectMany(v => v.Subsections).OrderBy(s => s.Order)
                    .Select(s => new { s.Id, s.Number, s.Text }).FirstOrDefault(),
            })
            .ToDictionaryAsync(n => n.Id, ct);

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
                subsectionNumber = n.FirstSubsection?.Number;
                snippet = PlainSnippetHtml(n.FirstSubsection?.Text ?? "");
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
                c.ByText, c.ByMeaning, c.ByCitation, normId, c.BySynonym));
        }

        return new SearchResult(query, hits, meaningUsed, matches);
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
    private async Task<List<TextRow>> TextSearchAsync(string query, CancellationToken ct)
    {
        var headlineOptions = $"StartSel={MarkStart}, StopSel={MarkEnd}, MaxWords=35, MinWords=12, MaxFragments=2, FragmentDelimiter=\" … \"";
        return await db.Database.SqlQuery<TextRow>($"""
            WITH q AS (SELECT replace(plainto_tsquery('german', {query})::text, '&', '|')::tsquery AS query)
            SELECT s."Id" AS "SubsectionId",
                   ts_headline('german', s."Text", q.query, {headlineOptions}) AS "Headline"
            FROM "Subsections" s
            JOIN "NormVersions" v ON v."Id" = s."NormVersionId" AND v."ValidTo" IS NULL
            CROSS JOIN q
            WHERE s."SearchVector" @@ q.query
            -- 1: поправка на длину абзаца (огромные таблицы иначе совпадают со всем)
            ORDER BY ts_rank_cd(s."SearchVector", q.query, 1) DESC, s."Id"
            LIMIT {CandidateLimit}
            """).ToListAsync(ct);
    }

    /// <summary>Нормы, в заголовке которых есть слова вопроса (по-немецки, через «ИЛИ»).</summary>
    private async Task<List<int>> TitleSearchAsync(string query, CancellationToken ct) =>
        await db.Database.SqlQuery<int>($"""
            WITH q AS (SELECT replace(plainto_tsquery('german', {query})::text, '&', '|')::tsquery AS query)
            SELECT n."Id" AS "Value"
            FROM "Norms" n
            CROSS JOIN q
            WHERE n."Title" IS NOT NULL
              AND to_tsvector('german', n."Title") @@ q.query
              AND EXISTS (SELECT 1 FROM "NormVersions" v WHERE v."NormId" = n."Id" AND v."ValidTo" IS NULL AND NOT v."IsRepealed")
            -- 2: делить на длину заголовка — "Diebstahl" выше, чем "Diebstahl mit Waffen; Bandendiebstahl; …"
            ORDER BY ts_rank(to_tsvector('german', n."Title"), q.query, 2) DESC, n."Id"
            LIMIT {CandidateLimit}
            """).ToListAsync(ct);

    // ---------- По смыслу ----------

    private async Task<(List<long> Ids, bool Used)> MeaningSearchAsync(string query, CancellationToken ct)
    {
        if (!options.Enabled || DateTimeOffset.UtcNow < _meaningUnavailableUntil) return ([], false);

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
            logger.LogWarning("Смысловой поиск недоступен на минуту: {Message}", ex.Message);
            return ([], false);
        }

        var queryVector = new Vector(vector);
        var model = embeddings.Model;
        var ids = await db.Database.SqlQuery<long>($"""
            SELECT e."SubsectionId" AS "Value"
            FROM "SubsectionEmbeddings" e
            JOIN "Subsections" s ON s."Id" = e."SubsectionId"
            JOIN "NormVersions" v ON v."Id" = s."NormVersionId" AND v."ValidTo" IS NULL
            WHERE e."Model" = {model}
            -- "+ 0": точный перебор, а не индекс HNSW (он отдаёт не больше hnsw.ef_search = 40 строк,
            -- а с фильтром по редакциям — ещё меньше). Для ~17 тыс. векторов ядра это быстро.
            ORDER BY (e."Embedding" <=> {queryVector}) + 0
            LIMIT {CandidateLimit}
            """).ToListAsync(ct);
        return (ids, true);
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
        public string? Headline;
    }
}
