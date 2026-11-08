using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using GesetzPortal.Ai.Consultation;
using GesetzPortal.Infrastructure.Search;
using Microsoft.Extensions.Logging;

namespace GesetzPortal.Ai.Search;

/// <summary>
/// Настройки переписывания вопроса перед поиском (решение S8, Q15), секция "QueryRewrite". Модель меняется
/// настройкой, как модель консультации (C1):
/// <list type="bullet">
/// <item><c>Provider = "Off"</c> — не переписывать (поиск только по исходному вопросу);</item>
/// <item><c>Provider = "Ollama"</c> — локальная модель (для разработки — gemma4:12b, бесплатно);</item>
/// <item><c>Provider = "Anthropic"</c> — Claude через платный API (например, Haiku) — только с согласия владельца.</item>
/// </list>
/// Какую модель взять для сайта, владелец решит вместе с хостингом (Q3).
/// </summary>
public sealed class QueryRewriteOptions
{
    public const string Section = "QueryRewrite";

    public string Provider { get; set; } = "Off";

    public string Model { get; set; } = "gemma4:12b";

    /// <summary>Адрес Ollama (для Provider = "Ollama").</summary>
    public string Endpoint { get; set; } = "http://127.0.0.1:11434";

    /// <summary>
    /// Сколько ждать ответа модели. Первый запрос загружает gemma в видеопамять (~8 с), дальше — 0,3–0,5 с.
    /// Не дождались — поиск идёт по исходному вопросу.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 20;

    /// <summary>Для Ollama: сколько держать модель в видеопамяти после запроса.</summary>
    public string KeepAlive { get; set; } = "30m";

    /// <summary>
    /// Инструкции: "Norms" — юридические слова и до 5 норм-кандидатов, каждая проверяется по базе (по умолчанию, решение
    /// владельца 07.11.2026, S21); "Default" — только 5–15 юридических слов; "Short" — 5–8 ключевых слов без общих
    /// (длинный запрос Haiku размывал поиск, контрольный ctl-1).
    /// </summary>
    public string Prompt { get; set; } = "Norms";

    /// <summary>
    /// Когда переписывать (решение владельца 07.11.2026, P9): "OnRequest" — только по кнопке «Искать точнее» с подписью, что
    /// вопрос обработает ИИ (по умолчанию; автоматический режим — только после ответа юриста); "Auto" — каждый поиск.
    /// </summary>
    public string Mode { get; set; } = "OnRequest";

    public bool OnRequest => !string.Equals(Mode.Trim(), "Auto", StringComparison.OrdinalIgnoreCase);

    public bool Enabled => !string.Equals(Provider.Trim(), "Off", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(Provider);
}

/// <summary>Инструкции для модели и очистка её ответа.</summary>
public static partial class QueryRewritePrompt
{
    /// <summary>
    /// Формат ответа: признак «правовой вопрос» отдельной строкой (решение владельца 03.11.2026), затем запрос. Признак —
    /// второй сигнал порога «подходящих норм» (S13a): ответ «no» — по переписанному не ищем и его не учитываем.
    /// </summary>
    public const string Format =
        " Answer in exactly two lines. Line 1: 'LEGAL: yes' if the text is a question or a problem that German law can " +
        "answer (rights and duties, contracts, rent, work, money, family, authorities, residence, asylum, taxes, fines, " +
        "courts, also when badly written or in another language), otherwise 'LEGAL: no' (greetings, nonsense, recipes, " +
        "weather, sports, trivia). Line 2: 'QUERY: ' followed by the search query; leave it empty if LEGAL is no.";

    public const string System =
        "You turn a layperson's question about German law (any language, may contain typos) into a short German search query " +
        "for a database of German federal statutes. Correct typos, identify what the person actually asks, and write 5-15 German " +
        "legal terms as they appear in statute texts (e.g. 'Kündigung Eigenbedarf Vermieter Familienangehörige'). " +
        "Do not name paragraph numbers." + Format;

    /// <summary>Короткий вариант: 5–8 ключевых слов, без общих слов, подходящих к любому вопросу.</summary>
    public const string Short =
        "You turn a layperson's question about German law (any language, may contain typos) into a German search query " +
        "for a database of German federal statutes. Correct typos and identify what the person actually asks. Write only 5-8 " +
        "key German legal terms that are specific to this question, as they appear in statute texts (e.g. 'Mietminderung Mangel " +
        "Mietsache'). Leave out general words that fit almost any legal question (Anspruch, Voraussetzungen, Gesetz, Frist, Antrag, " +
        "Recht, Regelung, Person) unless they are the core of the question. Do not name paragraph numbers." + Format;

    /// <summary>
    /// Вариант с нормами-кандидатами (замер 07.11.2026, задание владельца): как <see cref="System"/>, плюс третья строка до 5
    /// норм; код проверяет каждую по базе и выбрасывает несуществующие.
    /// </summary>
    public const string Norms =
        "You turn a layperson's question about German law (any language, may contain typos) into a short German search query " +
        "for a database of German federal statutes. Correct typos, identify what the person actually asks, and write 5-15 German " +
        "legal terms as they appear in statute texts (e.g. 'Kündigung Eigenbedarf Vermieter Familienangehörige'). " +
        "Do not name paragraph numbers in the query." +
        " Answer in exactly three lines. Line 1: 'LEGAL: yes' if the text is a question or a problem that German law can " +
        "answer (rights and duties, contracts, rent, work, money, family, authorities, residence, asylum, taxes, fines, " +
        "courts, also when badly written or in another language), otherwise 'LEGAL: no' (greetings, nonsense, recipes, " +
        "weather, sports, trivia). Line 2: 'QUERY: ' followed by the search query; leave it empty if LEGAL is no. " +
        "Line 3: 'NORMS: ' followed by up to 5 provisions of German federal law that most likely answer the question, as " +
        "citations separated by semicolons, e.g. '§ 573 BGB; § 573c BGB'. Only federal law; leave it empty if you are unsure.";

    /// <summary>Инструкции по названию из настройки <see cref="QueryRewriteOptions.Prompt"/>.</summary>
    public static string For(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "short" => Short,
        "norms" => Norms,
        _ => System,
    };

    /// <summary>
    /// Ответ модели → признак и запрос. Строки «LEGAL: yes/no» нет — считаем правовым (модель не ответила по формату,
    /// судить не по чему). «no» — запрос не нужен. «yes» без пригодного запроса — null (ответ непригоден, повтор).
    /// </summary>
    public static QueryRewrite? Parse(string reply)
    {
        var legal = LegalRegex().Match(reply);
        var isLegal = !legal.Success || legal.Groups[1].Value.ToLowerInvariant() is "yes" or "ja" or "true";
        if (!isLegal) return new QueryRewrite(false, null);
        // Строка «NORMS: …» (вариант «Norms») — отдельно, до очистки запроса (иначе её приняли бы за запрос)
        var normsMatch = NormsRegex().Match(reply);
        var norms = normsMatch.Success && normsMatch.Groups[1].Value.Trim().Length > 0 ? normsMatch.Groups[1].Value.Trim() : null;
        var query = Clean(NormsRegex().Replace(LegalRegex().Replace(reply, ""), ""));
        return query is null ? null : new QueryRewrite(true, query, norms);
    }

    [GeneratedRegex(@"^[\s*#>-]*norms?\s*:\s*\**(.*)$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex NormsRegex();

    [GeneratedRegex(@"^[\s*#>-]*(?:legal|rechtsfrage|rechtlich)\s*:\s*\**\s*(yes|no|ja|nein|true|false)\b.*$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex LegalRegex();

    /// <summary>Самый длинный допустимый запрос: дальше модель уже не перечисляет слова, а рассуждает.</summary>
    public const int MaxLength = 300;

    /// <summary>
    /// Запрос из ответа модели — без оформления и без номеров норм. Номера убираются: иначе выдуманная моделью
    /// ссылка («§ 573 BGB») сработала бы в поиске как прямая и встала первой. Модели не всегда пишут одну строку
    /// (Claude Haiku: сначала повторяет вопрос или пишет вступление «Hier ist der Suchbegriff:», запрос — ниже), поэтому:
    /// строка с подписью («Suchanfrage: …», «Пошуковий запит: …») — она; иначе последняя строка, которая не вопрос,
    /// не фраза с точкой и не вступление с двоеточием в конце. null — ответ непригоден.
    /// </summary>
    public static string? Clean(string reply)
    {
        var lines = reply.Split('\n').Select(l => l.Trim().Replace("**", "").Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('<') && !l.EndsWith(':'))
            .ToList();
        if (lines.Count == 0) return null;

        var labelled = lines.FirstOrDefault(l => LabelRegex().IsMatch(l));
        var line = labelled is not null
            ? LabelRegex().Replace(labelled, "")
            : lines.LastOrDefault(l => !l.EndsWith('?') && !l.EndsWith('.')) ?? lines[^1];

        line = CitationRegex().Replace(line, " ");
        line = line.Trim(' ', '"', '\'', '„', '“', '”', '«', '»', '`', '*', '.');
        line = SpacesRegex().Replace(line, " ").Trim();
        if (line.Length > MaxLength)
        {
            var cut = line.LastIndexOf(' ', MaxLength);
            line = line[..(cut > MaxLength / 2 ? cut : MaxLength)];
        }
        return line.Count(char.IsLetter) >= 3 ? line : null;
    }

    // «Suchanfrage:», «Query:», «Hier ist der Suchbegriff:», «Пошуковий запит:», «Запрос:»
    [GeneratedRegex(@"^(?:[\p{L} ]{0,25}\s)?(?:query|suchanfrage|suchbegriff|suche|search query|anfrage|запрос|пошуковий запит|sorgu)\s*:\s*", RegexOptions.IgnoreCase)]
    private static partial Regex LabelRegex();

    [GeneratedRegex(@"(?:§§?|Art\.|Artikel)\s*\d+\s*[a-z]?\b(?:\s*(?:Abs\.|Absatz)\s*\d+)?", RegexOptions.IgnoreCase)]
    private static partial Regex CitationRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();
}

/// <summary>
/// Переписывание вопроса языковой моделью. Запасной путь: сбой или пустой ответ — второй запрос с небольшой
/// случайностью (gemma при нулевой температуре иногда зацикливается, и Ollama обрывает ответ), снова сбой —
/// null, и поиск идёт только по исходному вопросу. Удачные ответы кэшируются: тот же вопрос на странице поиска
/// и в консультации не переписывается дважды.
/// </summary>
/// <param name="createModel">Модель по температуре; null — по настройкам (для тестов — подставная).</param>
public sealed class QueryRewriter(QueryRewriteOptions options, ILogger<QueryRewriter> logger,
    Func<double, IChatModel>? createModel = null) : IQueryRewriter
{
    private const int CacheSize = 2000;

    /// <summary>Сколько вопрос живёт в кэше: как поиск по короткой ссылке — час (D24; проверка безопасности 08.11.2026).</summary>
    public static readonly TimeSpan CacheLifetime = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<string, (QueryRewrite Result, DateTimeOffset Added)> _cache = new(StringComparer.Ordinal);
    private DateTimeOffset _lastSweep = DateTimeOffset.UtcNow;
    private readonly Lazy<IChatModel> _model = new(() => (createModel ?? (t => CreateModel(options, t)))(0));
    private readonly Lazy<IChatModel> _retryModel = new(() => (createModel ?? (t => CreateModel(options, t)))(0.4));

    public string ModelName => _model.Value.Name;

    public async Task<QueryRewrite?> RewriteAsync(string query, CancellationToken ct)
    {
        if (!options.Enabled) return null;
        var now = DateTimeOffset.UtcNow;
        if (_cache.TryGetValue(query, out var cached) && now - cached.Added < CacheLifetime) return cached.Result;

        var result = await TryAsync(_model.Value, query, ct) ?? await TryAsync(_retryModel.Value, query, ct);
        if (result is null)
        {
            // Текст вопроса в журнал не пишется: вопросы консультации — личные (C11)
            logger.LogWarning("Переписать вопрос не удалось — поиск только по исходному (знаков в вопросе: {Length})", query.Length);
            return null;
        }

        if (_cache.Count >= CacheSize) _cache.Clear();
        else if (now - _lastSweep > TimeSpan.FromMinutes(10))
        {
            // Старые вопросы удаляются из памяти, даже если их больше не спрашивают
            _lastSweep = now;
            foreach (var (key, entry) in _cache)
                if (now - entry.Added >= CacheLifetime) _cache.TryRemove(key, out _);
        }
        _cache[query] = (result, now);
        return result;
    }

    private async Task<QueryRewrite?> TryAsync(IChatModel model, string query, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        try
        {
            var reply = await model.CompleteAsync(QueryRewritePrompt.For(options.Prompt), query, timeout.Token);
            return QueryRewritePrompt.Parse(reply.Text);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Только тип ошибки: в сообщении модели может оказаться часть вопроса (проверка безопасности 08.11.2026)
            logger.LogWarning("Модель переписывания ({Model}) не ответила: {Error}", model.Name, ex.GetType().Name);
            return null;
        }
    }

    private static IChatModel CreateModel(QueryRewriteOptions options, double temperature) =>
        DependencyInjection.CreateModel(new ConsultationOptions
        {
            Provider = options.Provider,
            Model = options.Model,
            Endpoint = options.Endpoint,
            ContextTokens = 2048,
            MaxAnswerTokens = 140,
            Temperature = temperature,
            Think = "false",
            Effort = "low",
            KeepAlive = options.KeepAlive,
        });
}
