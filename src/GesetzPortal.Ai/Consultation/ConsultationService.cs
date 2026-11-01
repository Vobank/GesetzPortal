using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Ai.Consultation;

/// <summary>Что показывается модели: вопрос, найденные нормы и готовые инструкции + сообщение.</summary>
public sealed record ConsultationContext(string Question, IReadOnlyList<ContextNorm> Norms, string System, string User);

public sealed record ConsultationResult(
    ConsultationContext Context,
    string Model,
    ConsultationStatus Status,
    string Text,
    IReadOnlyList<CheckedCitation> Citations,
    TimeSpan Duration,
    int? InputTokens,
    int? OutputTokens);

/// <summary>
/// Консультация по схеме RAG (решение D2): поиск норм ядра → инструкции + найденные нормы → модель →
/// статус ответа и проверка каждой ссылки по базе. Переформулировки вопроса нет (Q1, пока не решён).
/// </summary>
public sealed class ConsultationService(GesetzPortalDbContext db, LawSearch search, IChatModel model, ConsultationOptions options)
{
    public string ModelName => model.Name;

    /// <summary>Поиск норм и подготовка запроса к модели (без вызова модели).</summary>
    public async Task<ConsultationContext> PrepareAsync(string question, CancellationToken ct)
    {
        // Берём с запасом: нормы законов вне ядра консультации отбрасываются
        var found = await search.SearchAsync(question, options.ContextNorms * 2, ct);
        var normIds = found.Hits.Select(h => h.NormId).Where(id => id > 0).ToList();

        var allowed = await db.Norms.AsNoTracking()
            .Where(n => normIds.Contains(n.Id) && n.Law.IsConsultationEnabled)
            .Select(n => n.Id)
            .ToListAsync(ct);

        var hits = found.Hits.Where(h => allowed.Contains(h.NormId)).Take(options.ContextNorms).ToList();
        var ids = hits.Select(h => h.NormId).ToList();

        var texts = (await db.Subsections.AsNoTracking()
                .Where(s => ids.Contains(s.NormVersion.NormId) && s.NormVersion.ValidTo == null)
                .OrderBy(s => s.Order)
                .Select(s => new { s.NormVersion.NormId, s.Text })
                .ToListAsync(ct))
            .GroupBy(s => s.NormId)
            .ToDictionary(g => g.Key, g => string.Join("\n", g.Select(s => s.Text)));

        var norms = hits
            .Select(h => new ContextNorm(h.NormId, h.LawSlug, h.Segment, h.Citation.ToString(), h.NormTitle, h.LawTitle,
                Truncate(texts.GetValueOrDefault(h.NormId, ""), options.MaxCharsPerNorm)))
            .ToList();

        return new ConsultationContext(question, norms, ConsultationPrompt.System, ConsultationPrompt.BuildUser(question, norms));
    }

    public async Task<ConsultationResult> AnswerAsync(string question, CancellationToken ct)
    {
        var context = await PrepareAsync(question, ct);
        var reply = await model.CompleteAsync(context.System, context.User, ct);
        return await EvaluateAsync(context, model.Name, reply, ct);
    }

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

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max].TrimEnd() + " […]";
}
