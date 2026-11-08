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

/// <summary>
/// Уточнение в «деле» (Q28): прошлые вопросы и краткие выводы ответов. Модели — только для понимания вопроса, ссылки —
/// только на нормы из &lt;norms&gt;; поиск — по первому вопросу вместе с уточнением.
/// </summary>
public sealed record CaseHistory(IReadOnlyList<(string Question, string Answer)> Earlier)
{
    /// <summary>Текст для поиска норм: первый вопрос дела и уточнение.</summary>
    public string SearchText(string followUp) => Earlier.Count == 0 ? followUp : $"{Earlier[0].Question}\n{followUp}";
}

/// <summary>Ответ модели после проверки языка; <paramref name="FirstAttempt"/> — первый ответ, если был повторный запрос.</summary>
public sealed record LanguageCheckedReply(ChatReply Reply, ChatReply? FirstAttempt)
{
    public bool Retried => FirstAttempt is not null;
}

/// <summary>Этап ответа для страницы ожидания: ищем нормы → готовим ответ → проверяем ссылки.</summary>
public enum ConsultationStage { Searching, Answering, Checking }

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
    bool LanguageRetried = false,
    IReadOnlyList<SearchHit>? OutsideCoreHints = null)
{
    /// <summary>
    /// Отказ «в нормах ответа нет», а поиск по всем законам нашёл нормы законов вне ядра (Q19): подсказка, где читать.
    /// Это результаты поиска, а не ответ: модель их не видела, ссылки построил код.
    /// </summary>
    public IReadOnlyList<SearchHit> Hints => OutsideCoreHints ?? [];

    /// <summary>Слова от первого лица в ответе (стиль — безлично, как справка; 09.11.2026): для журнала и пробы.</summary>
    public IReadOnlyList<string> FirstPerson => AnswerStyle.FirstPerson(Text);

    /// <summary>Ответ определённо не на языке вопроса (и после повторного запроса).</summary>
    public bool WrongLanguage => ExpectedLanguage is not null && AnswerLanguage is not null && AnswerLanguage != ExpectedLanguage;
}

/// <summary>
/// Консультация по схеме RAG (решение D2): поиск норм ядра → инструкции + найденные нормы → модель →
/// статус ответа и проверка каждой ссылки по базе. Поиск может дополнительно искать по переписанному вопросу (S8).
/// </summary>
public sealed partial class ConsultationService(GesetzPortalDbContext db, LawSearch search, IChatModel model, ConsultationOptions options,
    TermGlossary? glossary = null)
{
    private readonly TermGlossary _glossary = glossary ?? new TermGlossary();

    public string ModelName => model.Name;

    /// <summary>Поиск норм и подготовка запроса к модели (без вызова модели).</summary>
    public async Task<ConsultationContext> PrepareAsync(string question, CancellationToken ct, CaseHistory? history = null)
    {
        var searchText = history?.SearchText(question) ?? question;
        // Поиск только по законам ядра (S3a): иначе нормы остальных ~6100 законов занимали бы места среди найденного
        // и вытесняли нормы ядра. С запасом — для норм словаря и на случай, если проверка ниже что-то отбросит
        var found = await search.SearchAsync(searchText, options.ContextNorms * 2, ct, scope: SearchScope.ConsultationCore);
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
            ConsultationPrompt.BuildUser(question, norms, terms, glossaryTerms, history?.Earlier), found.Rewritten);
    }

    /// <param name="pageLanguage">Язык страницы: запасной вариант, если язык вопроса не определился.</param>
    /// <param name="history">Уточнение в «деле»: прошлые вопросы и выводы (Q28).</param>
    /// <param name="onStage">
    /// Этапы для страницы ожидания (замечание владельца 09.11.2026): нормы найдены — <see cref="ConsultationStage.Answering"/>
    /// (с найденными нормами), ответ модели получен — <see cref="ConsultationStage.Checking"/> (проверка ссылок).
    /// </param>
    public async Task<ConsultationResult> AnswerAsync(string question, string? pageLanguage, CancellationToken ct, CaseHistory? history = null,
        Func<ConsultationStage, ConsultationContext, Task>? onStage = null)
    {
        var context = await PrepareAsync(question, ct, history);
        if (onStage is not null) await onStage(ConsultationStage.Answering, context);
        var expected = AnswerLanguage.DetectQuestion(question) ?? pageLanguage;
        LanguageCheckedReply reply;
        if (options.VerifyNorms)
            (context, reply, _, _) = await CompleteWithCheckAsync(context, expected, ct);   // второй заход (C15)
        else
            reply = await CompleteAsync(model, context, expected, options.RetryWrongLanguage, ct);

        if (onStage is not null) await onStage(ConsultationStage.Checking, context);
        var result = await EvaluateAsync(context, model.Name, reply.Reply, ct);
        var answerLanguage = AnswerLanguage.DetectAnswer(reply.Reply.Text);

        IReadOnlyList<SearchHit> hints = [];
        if (result.Status == ConsultationStatus.NoBasis && options.OutsideCoreHints)
        {
            hints = await OutsideCoreHintsAsync(context, ct);
            if (options.CountRefusals) await CountRefusalAsync(hints, ct);
        }
        return result with { ExpectedLanguage = expected, AnswerLanguage = answerLanguage, LanguageRetried = reply.Retried, OutsideCoreHints = hints };
    }

    /// <summary>Сколько ссылок на нормы вне ядра показывать при отказе (решение владельца Q19).</summary>
    public const int MaxOutsideCoreHints = 3;

    /// <summary>
    /// Нормы законов вне ядра для подсказки при отказе (Q19): тот же вопрос (и тот же переписанный, S8 — модель второй раз
    /// не вызывается) ищется по всем законам; берутся нормы из первых пяти, найденные поиском по смыслу, — не больше
    /// <see cref="MaxOutsideCoreHints"/>. Нормы ядра не берутся: по ним консультация уже ответила отказом.
    /// </summary>
    public async Task<IReadOnlyList<SearchHit>> OutsideCoreHintsAsync(ConsultationContext context, CancellationToken ct)
    {
        var found = await search.SearchAsync(context.Question, 5, ct, scope: SearchScope.AllLaws,
            rewrittenQuery: context.SearchQuery, allowRewrite: false);
        var slugs = found.Hits.Select(h => h.LawSlug).Distinct().ToList();
        var core = await db.Laws.AsNoTracking()
            .Where(l => slugs.Contains(l.Slug) && l.IsConsultationEnabled)
            .Select(l => l.Slug)
            .ToListAsync(ct);
        return SelectHints(found.Hits, core.ToHashSet());
    }

    /// <summary>
    /// Насколько близкой по смыслу должна быть норма подсказки (косинусное расстояние bge-m3). Замер 02.11.2026: у нужных
    /// норм 10 вопросов вне ядра — 0,28–0,43, у случайных норм на вопросы без основания («Hundesteuer in München»,
    /// «развод в Австрии», «рецепт штруделя») — 0,48–0,58.
    /// </summary>
    public const double MaxHintDistance = 0.45;

    /// <summary>
    /// Отбор подсказок: нормы вне ядра, найденные поиском по смыслу (не только словарём синонимов) и достаточно близкие
    /// (<see cref="MaxHintDistance"/>), в порядке поиска, не больше <see cref="MaxOutsideCoreHints"/>.
    /// </summary>
    public static IReadOnlyList<SearchHit> SelectHints(IEnumerable<SearchHit> hits, IReadOnlySet<string> coreLawSlugs) =>
        hits.Where(h => !h.BySynonym && h.ByMeaning && h.MeaningDistance <= MaxHintDistance && !coreLawSlugs.Contains(h.LawSlug))
            .Take(MaxOutsideCoreHints).ToList();

    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    /// <summary>
    /// Счётчик отказов по законам (Q19): +1 за день каждому закону подсказок. Только сокращение и дата — без вопроса.
    /// </summary>
    public async Task CountRefusalAsync(IEnumerable<SearchHit> hints, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Berlin).DateTime);
        foreach (var abbreviation in hints.Select(h => h.LawAbbreviation).Distinct())
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "RefusalLawCounts" ("Date", "LawAbbreviation", "Count") VALUES ({today}, {abbreviation}, 1)
                ON CONFLICT ("Date", "LawAbbreviation") DO UPDATE SET "Count" = "RefusalLawCounts"."Count" + 1
                """, ct);
        }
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

        // Сокращение без года («BABRiGeschwV» для «BABRiGeschwV 1978»): только если такой закон один (C15, CHECK)
        foreach (var group in lawByKey.Where(k => YearSuffix().IsMatch(k.Key)).ToList()
                     .GroupBy(k => YearSuffix().Replace(k.Key, "")))
        {
            if (group.Key.Length > 0 && char.IsLetter(group.Key[^1]) && group.Select(g => g.Value.Id).Distinct().Count() == 1)
                lawByKey.TryAdd(group.Key, group.First().Value);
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

    [System.Text.RegularExpressions.GeneratedRegex(@"(19|20)\d\d$")]
    private static partial System.Text.RegularExpressions.Regex YearSuffix();

    // ---------- Второй заход (C15): нормы, которые модель назвала в строке CHECK ----------

    /// <summary>
    /// Нормы из строки «CHECK:» черновика → текст действующей редакции из базы (все законы, не только ядро). Несуществующие,
    /// уже показанные и повторы отбрасываются; не больше <see cref="ConsultationOptions.MaxCheckNorms"/>.
    /// </summary>
    public async Task<IReadOnlyList<ContextNorm>> ResolveRequestedAsync(IEnumerable<string> requested, IReadOnlyList<ContextNorm> shown,
        CancellationToken ct)
    {
        var directory = await NormDirectoryAsync(ct);
        var ids = new List<int>();
        foreach (var item in requested)
        {
            foreach (var r in ReferenceExtractor.Extract(item))
            {
                if (r.IsExternal || r.LawAbbreviation is null) continue;
                if (directory.Resolve(r.LawAbbreviation, r.Kind, r.NormNumber) is not { } found) continue;
                if (shown.Any(n => n.NormId == found.NormId) || ids.Contains(found.NormId)) continue;
                ids.Add(found.NormId);
            }
            if (ids.Count >= options.MaxCheckNorms) break;
        }
        if (ids.Count == 0) return [];
        ids = ids.Take(options.MaxCheckNorms).ToList();

        var rows = await db.Norms.AsNoTracking()
            .Where(n => ids.Contains(n.Id))
            .Select(n => new { n.Id, n.Kind, n.Number, n.Title, n.Law.Slug, n.Law.Abbreviation, n.Law.OfficialAbbreviation, LawTitle = n.Law.Title })
            .ToListAsync(ct);
        var texts = (await db.Subsections.AsNoTracking()
                .Where(s => ids.Contains(s.NormVersion.NormId) && s.NormVersion.ValidTo == null)
                .OrderBy(s => s.Order)
                .Select(s => new { s.NormVersion.NormId, s.Text })
                .ToListAsync(ct))
            .GroupBy(s => s.NormId)
            .ToDictionary(g => g.Key, g => string.Join("\n", g.Select(s => s.Text)));

        return ids.Select(id => rows.First(r => r.Id == id))
            .Where(r => texts.ContainsKey(r.Id))
            .Select(r => new ContextNorm(r.Id, r.Slug, r.Number!,
                $"{(r.Kind == NormKind.Article ? "Art." : "§")} {r.Number} {LawNames.DisplayAbbreviation(r.OfficialAbbreviation, r.Abbreviation)}",
                r.Title, r.LawTitle, Truncate(texts[r.Id], options.MaxCharsPerNorm)))
            .ToList();
    }

    /// <summary>Нормы вне ядра консультации среди добавленных вторым заходом — в счётчик для юриста (C15).</summary>
    public async Task CountOutsideCoreAsync(IReadOnlyList<ContextNorm> added, CancellationToken ct)
    {
        var ids = added.Select(n => n.NormId).ToList();
        var outside = await db.Norms.AsNoTracking()
            .Where(n => ids.Contains(n.Id) && !n.Law.IsConsultationEnabled)
            .Select(n => n.Id)
            .ToListAsync(ct);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Berlin).DateTime);
        foreach (var n in added.Where(n => outside.Contains(n.NormId)))
        {
            // Citation: «§ 1 BABRiGeschwV 1978» → норма «§ 1», закон «BABRiGeschwV 1978»
            var parts = n.Citation.Split(' ', 3);
            var norm = parts.Length == 3 ? $"{parts[0]} {parts[1]}" : n.Citation;
            var law = parts.Length == 3 ? parts[2] : n.LawSlug;
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO "OutsideCoreNormCounts" ("Date", "LawAbbreviation", "Norm", "Count") VALUES ({today}, {law}, {norm}, 1)
                ON CONFLICT ("Date", "LawAbbreviation", "Norm") DO UPDATE SET "Count" = "OutsideCoreNormCounts"."Count" + 1
                """, ct);
        }
    }

    /// <summary>
    /// Ответ со вторым заходом: черновик с правилом CHECK → нормы из базы → ответ заново с ними (в конце &lt;norms&gt; того же
    /// запроса). Ничего не названо или ничего не нашлось — ответом остаётся черновик (без строки CHECK).
    /// </summary>
    public async Task<(ConsultationContext Context, LanguageCheckedReply Reply, IReadOnlyList<ContextNorm> Added, string Draft)> CompleteWithCheckAsync(
        ConsultationContext context, string? expectedLanguage, CancellationToken ct)
    {
        var draft = await CompleteAsync(model, context with { System = ConsultationPrompt.SystemWithCheck }, expectedLanguage,
            options.RetryWrongLanguage, ct);
        var (draftText, requested) = ConsultationPrompt.SplitCheck(draft.Reply.Text);
        var added = requested.Count > 0 ? await ResolveRequestedAsync(requested, context.Norms, ct) : [];
        if (added.Count == 0)
            return (context, draft with { Reply = draft.Reply with { Text = draftText } }, added, draft.Reply.Text);

        if (options.CountOutsideCore) await CountOutsideCoreAsync(added, ct);

        var extended = context with
        {
            Norms = context.Norms.Concat(added).ToList(),
            User = ConsultationPrompt.AppendNorms(context.User, context.Norms.Count, added),
        };
        var final = await CompleteAsync(model, extended, expectedLanguage, options.RetryWrongLanguage, ct);
        var combined = Combine(draft.Reply, final.Reply);
        return (extended, new LanguageCheckedReply(combined with { Text = ConsultationPrompt.SplitCheck(combined.Text).Text }, final.FirstAttempt), added,
            draft.Reply.Text);
    }
}
