using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Glossary;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Ai.Consultation;

/// <summary>Что показывается модели: вопрос, найденные нормы и готовые инструкции + сообщение.</summary>
/// <param name="SearchQuery">Переписанный вопрос, по которому дополнительно искали нормы (S8); модели не показывается.</param>
public sealed record ConsultationContext(string Question, IReadOnlyList<ContextNorm> Norms, string System, string User,
    string? SearchQuery = null);

/// <summary>Ответ модели после проверки языка; <paramref name="FirstAttempt"/> — первый ответ, если был повторный запрос.</summary>
public sealed record LanguageCheckedReply(ChatReply Reply, ChatReply? FirstAttempt)
{
    public bool Retried => FirstAttempt is not null;
}

public sealed record ConsultationResult(
    ConsultationContext Context,
    string Model,
    ConsultationStatus Status,
    string Text,
    IReadOnlyList<CheckedCitation> Citations,
    TimeSpan Duration,
    int? InputTokens,
    int? OutputTokens,
    string? ExpectedLanguage = null,
    string? AnswerLanguage = null,
    bool LanguageRetried = false)
{
    /// <summary>Ответ определённо не на языке вопроса (и после повторного запроса).</summary>
    public bool WrongLanguage => ExpectedLanguage is not null && AnswerLanguage is not null && AnswerLanguage != ExpectedLanguage;
}

/// <summary>
/// Консультация по схеме RAG (решение D2): поиск норм ядра → инструкции + найденные нормы → модель →
/// статус ответа и проверка каждой ссылки по базе. Поиск может дополнительно искать по переписанному вопросу (S8).
/// </summary>
public sealed class ConsultationService(GesetzPortalDbContext db, LawSearch search, IChatModel model, ConsultationOptions options,
    TermGlossary? glossary = null)
{
    private readonly TermGlossary _glossary = glossary ?? new TermGlossary();

    public string ModelName => model.Name;

    /// <summary>Поиск норм и подготовка запроса к модели (без вызова модели).</summary>
    public async Task<ConsultationContext> PrepareAsync(string question, CancellationToken ct)
    {
        // Поиск только по законам ядра (S3a): иначе нормы остальных ~6100 законов занимали бы места среди найденного
        // и вытесняли нормы ядра. С запасом — для норм словаря и на случай, если проверка ниже что-то отбросит
        var found = await search.SearchAsync(question, options.ContextNorms * 2, ct, scope: SearchScope.ConsultationCore);
        var normIds = found.Hits.Select(h => h.NormId).Where(id => id > 0).ToList();

        // Вторая проверка: прямая ссылка в вопросе («§ 1 PatG») и нормы словаря могут быть вне ядра
        var allowed = await db.Norms.AsNoTracking()
            .Where(n => normIds.Contains(n.Id) && n.Law.IsConsultationEnabled)
            .Select(n => n.Id)
            .ToListAsync(ct);

        // Нормы словаря синонимов (Q14) — сверх найденных, не вытесняя их (и те, что поиск нашёл ниже шестого места)
        var hits = found.ContextHits(options.ContextNorms, options.MaxDictionaryNorms, h => allowed.Contains(h.NormId)).ToList();
        var ids = hits.Select(h => h.NormId).ToList();

        var texts = (await db.Subsections.AsNoTracking()
                .Where(s => ids.Contains(s.NormVersion.NormId) && s.NormVersion.ValidTo == null)
                .OrderBy(s => s.Order)
                .Select(s => new { s.NormVersion.NormId, s.Text })
                .ToListAsync(ct))
            .GroupBy(s => s.NormId)
            .ToDictionary(g => g.Key, g => string.Join("\n", g.Select(s => s.Text)));

        var limits = CharLimits(hits.Select(h => texts.GetValueOrDefault(h.NormId, "").Length).ToList(),
            options.MaxCharsPerNorm, options.MaxCharsTotal);
        var norms = hits
            .Select((h, i) => new ContextNorm(h.NormId, h.LawSlug, h.Segment, h.Citation.ToString(), h.NormTitle, h.LawTitle,
                Truncate(texts.GetValueOrDefault(h.NormId, ""), limits[i])))
            .ToList();

        var terms = found.Terms.Select(t => new ContextTerm(t.Matched, t.Term, t.Note)).ToList();

        // Переводы юридических терминов на язык вопроса (глоссарий, D7): термины показанных норм
        var glossaryTerms = options.UseGlossary
            ? TermGlossary.Select(await _glossary.GetAsync(db, ct), norms.Select(n => (n.NormId, n.Text)).ToList(),
                AnswerLanguage.DetectQuestion(question), options.MaxGlossaryTerms)
            : [];

        return new ConsultationContext(question, norms, ConsultationPrompt.System,
            ConsultationPrompt.BuildUser(question, norms, terms, glossaryTerms), found.Rewritten);
    }

    /// <param name="pageLanguage">Язык страницы: запасной вариант, если язык вопроса не определился.</param>
    public async Task<ConsultationResult> AnswerAsync(string question, string? pageLanguage, CancellationToken ct)
    {
        var context = await PrepareAsync(question, ct);
        var expected = AnswerLanguage.DetectQuestion(question) ?? pageLanguage;
        var reply = await CompleteAsync(model, context, expected, options.RetryWrongLanguage, ct);

        var result = await EvaluateAsync(context, model.Name, reply.Reply, ct);
        var answerLanguage = AnswerLanguage.DetectAnswer(reply.Reply.Text);
        return result with { ExpectedLanguage = expected, AnswerLanguage = answerLanguage, LanguageRetried = reply.Retried };
    }

    /// <summary>
    /// Запрос к модели; если ответ определённо не на языке вопроса — один повторный запрос с напоминанием (C5).
    /// Время и токены двух запросов складываются. Второй ответ берётся в любом случае: хуже первого он не бывает
    /// по языку, а проверка ссылок идёт по нему.
    /// </summary>
    public static async Task<LanguageCheckedReply> CompleteAsync(
        IChatModel model, ConsultationContext context, string? expectedLanguage, bool retryWrongLanguage, CancellationToken ct)
    {
        var reply = await model.CompleteAsync(context.System, context.User, ct);
        if (!retryWrongLanguage || !AnswerLanguage.IsWrong(reply.Text, expectedLanguage)) return new(reply, null);

        var second = await model.CompleteAsync(context.System, context.User + AnswerLanguage.Reminder(expectedLanguage!), ct);
        return new(Combine(reply, second), reply);
    }

    /// <summary>Итог двух запросов: текст второго, время и токены — сумма.</summary>
    public static ChatReply Combine(ChatReply first, ChatReply second) => second with
    {
        Duration = first.Duration + second.Duration,
        InputTokens = first.InputTokens + second.InputTokens,
        OutputTokens = first.OutputTokens + second.OutputTokens,
    };

    /// <summary>Разбор ответа любой модели (в том числе полученного вне сайта) и проверка ссылок.</summary>
    public async Task<ConsultationResult> EvaluateAsync(ConsultationContext context, string modelName, ChatReply reply, CancellationToken ct)
    {
        var (status, text) = ConsultationPrompt.ParseReply(reply.Text);
        if (reply.StopReason == "refusal") status = ConsultationStatus.NoBasis;

        var directory = await NormDirectoryAsync(ct);

        // Нормы, на которые ссылается текст показанных норм: модель может повторить такую ссылку
        var shownIds = context.Norms.Select(n => n.NormId).ToList();
        var mentioned = (await db.CrossReferences.AsNoTracking()
                .Where(r => shownIds.Contains(r.SourceSubsection.NormVersion.NormId)
                    && r.SourceSubsection.NormVersion.ValidTo == null && r.TargetNormId != null)
                .Select(r => r.TargetNormId!.Value)
                .ToListAsync(ct))
            .ToHashSet();

        var citations = CitationChecker.Check(text, context.Norms, directory.LawKnown, directory.Resolve, mentioned);
        return new ConsultationResult(context, modelName, status, text, citations, reply.Duration, reply.InputTokens, reply.OutputTokens);
    }

    // ---------- Справочник норм для проверки ссылок ----------

    private NormDirectory? _directory;

    private async Task<NormDirectory> NormDirectoryAsync(CancellationToken ct)
    {
        if (_directory is not null) return _directory;

        var laws = await db.Laws.AsNoTracking()
            .Select(l => new { l.Id, l.Slug, l.Abbreviation, l.OfficialAbbreviation })
            .ToListAsync(ct);
        var norms = await db.Norms.AsNoTracking()
            .Where(n => n.Number != null && (n.Kind == NormKind.Section || n.Kind == NormKind.Article)
                && n.Versions.Any(v => v.ValidTo == null))
            .Select(n => new { n.Id, n.LawId, n.Kind, n.Number })
            .ToListAsync(ct);

        var lawByKey = new Dictionary<string, (int Id, string Slug)>();
        foreach (var l in laws)
        {
            foreach (var key in new[] { l.Abbreviation, l.OfficialAbbreviation, LawNames.DisplayAbbreviation(l.OfficialAbbreviation, l.Abbreviation) })
                if (key is not null) lawByKey.TryAdd(ReferenceExtractor.NormalizeAbbreviation(key), (l.Id, l.Slug));
        }

        var normByKey = norms
            .GroupBy(n => (n.LawId, n.Kind, n.Number!))
            .ToDictionary(g => g.Key, g => g.First().Id);

        return _directory = new NormDirectory(lawByKey, normByKey);
    }

    private sealed class NormDirectory(
        Dictionary<string, (int Id, string Slug)> lawByKey,
        Dictionary<(int LawId, NormKind Kind, string Number), int> normByKey)
    {
        public bool LawKnown(string abbreviation) =>
            lawByKey.ContainsKey(ReferenceExtractor.NormalizeAbbreviation(abbreviation));

        public (string LawSlug, string Segment, int NormId)? Resolve(string abbreviation, NormKind kind, string number)
        {
            if (!lawByKey.TryGetValue(ReferenceExtractor.NormalizeAbbreviation(abbreviation), out var law)) return null;
            return normByKey.TryGetValue((law.Id, kind, number), out var normId) ? (law.Slug, number, normId) : null;
        }
    }

    /// <summary>
    /// Предел для каждой нормы: не больше <paramref name="perNorm"/>, а если вместе больше <paramref name="total"/>,
    /// длинные нормы укорачиваются до общей планки так, чтобы сумма уложилась (короткие не трогаются).
    /// </summary>
    public static IReadOnlyList<int> CharLimits(IReadOnlyList<int> lengths, int perNorm, int total)
    {
        var capped = lengths.Select(l => Math.Min(l, perNorm)).ToList();
        if (capped.Sum() <= total) return capped;

        // Планка c: сумма min(l, c) = total; ищем по возрастанию длин
        var sorted = capped.OrderBy(l => l).ToList();
        var budget = total;
        var cap = 0;
        for (var i = 0; i < sorted.Count; i++)
        {
            var share = budget / (sorted.Count - i);
            if (sorted[i] <= share) { budget -= sorted[i]; continue; }
            cap = share;
            break;
        }
        return capped.Select(l => cap == 0 ? l : Math.Min(l, cap)).ToList();
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max].TrimEnd() + " […]";
}
