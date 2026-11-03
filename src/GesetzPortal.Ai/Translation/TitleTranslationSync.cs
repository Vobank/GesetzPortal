using GesetzPortal.Ai.Consultation;
using GesetzPortal.Core.Localization;
using GesetzPortal.Core.Translation;
using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Reading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GesetzPortal.Ai.Translation;

/// <summary>
/// Перевод заголовков, которых ещё нет в базе (Q22). Два прохода: общий — заголовки норм законов из
/// <see cref="TitleTranslationOptions.Scope"/> и названия законов, один перевод на немецкий текст; с учётом закона — для
/// законов из <see cref="TitleTranslationOptions.ContextScope"/> свой перевод в каждом законе, в запросе — закон и раздел
/// оглавления. Повторный запуск переводит только то, чего нет: так при ежедневном импорте переводятся новые и изменённые
/// заголовки (изменённый заголовок — новый немецкий текст), а всё, что не успело из-за предела стоимости или не прошло
/// проверку, — при следующем прогоне.
/// </summary>
public sealed class TitleTranslationSync(GesetzPortalDbContext db, TitleTranslationOptions options, ILogger<TitleTranslationSync> logger,
    Func<TitleTranslationOptions, IChatModel>? createModel = null)
{
    public const string General = "общий";
    public const string InLawContext = "с учётом закона";
    public const string Sections = "разделы оглавления";

    /// <summary>
    /// Итог прохода для журнала: сколько было нужно, переведено, не прошло проверку, токены и стоимость по ответам API.
    /// <see cref="Remaining"/> — осталось на следующий прогон (не прошедшие проверку и не начатые из-за предела).
    /// </summary>
    public sealed record Summary(string Language, string Kind, int Needed, int Translated, int Failed, long InputTokens, long OutputTokens,
        decimal CostUsd, bool StoppedByBudget, string? Error, decimal MaxCostUsd)
    {
        public int Remaining => Needed - Translated;
    }

    public async Task<IReadOnlyList<Summary>> RunAsync(CancellationToken ct, decimal? maxCostUsd = null)
    {
        var budget = new TranslationBudget(maxCostUsd ?? options.MaxCostUsd, options.InputPricePerMTok, options.OutputPricePerMTok);
        var model = (createModel ?? CreateModel)(options);
        var wanted = options.Passes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Wanted(string pass) => wanted.Count == 0 || wanted.Contains(pass);
        var passes = new (string Kind, List<TitleSource> Sources)[]
        {
            (General, Wanted("General") ? await CollectAsync(ct) : []),
            (InLawContext, Wanted("InLaw") ? await CollectInLawContextAsync(ct) : []),
            (Sections, Wanted("Sections") ? await CollectSectionsAsync(ct) : []),
        };
        var result = new List<Summary>();
        var export = options.ExportFile.Trim() != "";

        try
        {
            foreach (var code in options.Languages)
            {
                if (!SupportedLanguages.TryGet(code, out var language) || code == "de") continue;
                var glossary = options.UseGlossary ? await GlossaryAsync(code, ct) : null;
                var translator = new TitleTranslator(model, options, budget, glossary, _rules);
                // Сравнение вариантов (ExportFile): переводить всё заново, в базу не писать
                HashSet<string> existing = export ? [] : (await db.TitleTranslations.AsNoTracking().Where(t => t.LanguageCode == code)
                    .Select(t => new { t.LawSlug, t.SourceHash }).ToListAsync(ct))
                    .Select(t => Key(t.LawSlug, t.SourceHash)).ToHashSet();
                foreach (var (kind, sources) in passes)
                {
                    if (sources.Count == 0) continue;
                    var summary = await PassAsync(code, language, kind, sources, existing, translator, budget, ct);
                    result.Add(summary);
                    if (summary.StoppedByBudget || summary.Error is not null) return result;
                }
            }
            return result;
        }
        finally
        {
            if (export)
            {
                await File.WriteAllTextAsync(options.ExportFile, System.Text.Json.JsonSerializer.Serialize(_exported,
                    new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), ct);
                logger.LogInformation("Переводы для сравнения записаны в {File}: {Count}", options.ExportFile, _exported.Count);
            }
        }
    }

    /// <summary>Переводы для сравнения (режим ExportFile): язык, закон, немецкий заголовок, подсказка, перевод.</summary>
    public sealed record ExportedTranslation(string Language, string Kind, string LawSlug, string Source, string Context, string Text, string Model);

    private readonly List<ExportedTranslation> _exported = [];

    /// <summary>Правила перевода (translation-glossary.json).</summary>
    private readonly TranslationGlossary _rules = TranslationGlossary.Load();

    /// <summary>Глоссарий для языка: немецкий термин → перевод (решение владельца 03.11.2026 — термины должны совпадать).</summary>
    private async Task<Dictionary<string, string>> GlossaryAsync(string code, CancellationToken ct) =>
        (await db.LegalTermTranslations.AsNoTracking()
            .Where(t => t.LanguageCode == code && t.Translation != "")
            .Select(t => new { t.LegalTerm.Term, t.Translation })
            .ToListAsync(ct))
        .GroupBy(t => t.Term).ToDictionary(g => g.Key, g => g.First().Translation);

    private async Task<Summary> PassAsync(string code, Language language, string kind, List<TitleSource> sources, HashSet<string> existing,
        TitleTranslator translator, TranslationBudget budget, CancellationToken ct)
    {
        // Новое правило глоссария — заголовки под ним переводятся заново, их переводы заменяются
        var needed = sources.Where(s => !existing.Contains(Key(s.LawSlug ?? "", TitleTranslations.Hash(s.Text)))
            || options.RetranslateGlossaryMatches && _rules.Covers(s)).ToList();
        logger.LogInformation("Перевод заголовков на {Lang} ({Kind}): нужно {Count} (уже есть {Existing})", code, kind, needed.Count,
            sources.Count - needed.Count);

        long input0 = budget.InputTokens, output0 = budget.OutputTokens;
        var saved = 0;
        var failed = 0;
        TranslationRun? last = null;
        // Порциями по 2 000: переведённое сохраняется по ходу, остановка по пределу ничего не теряет
        foreach (var part in needed.Chunk(2000))
        {
            last = await translator.TranslateAsync(part, language, ct);
            var byId = part.ToDictionary(s => s.Id);
            if (options.ExportFile.Trim() != "")
            {
                foreach (var (id, text) in last.Translations)
                    _exported.Add(new ExportedTranslation(code, kind, byId[id].LawSlug ?? "", byId[id].Text, byId[id].Context, text, translator.ModelName));
                saved += last.Translations.Count;
            }
            else
                saved += await SaveAsync(code, last.Translations.Select(kv => (byId[kv.Key], kv.Value)), translator.ModelName, ct,
                    overwrite: options.RetranslateGlossaryMatches);
            failed += last.Failed.Count;
            foreach (var r in last.Rejected ?? [])
                logger.LogWarning("Перевод не прошёл проверку: {Reason} — {Count} раз; примеры: {Examples}", r.Reason, r.Count,
                    string.Join(" | ", r.Examples));
            logger.LogInformation("Переведено {Saved} из {Needed} ({Kind}), стоимость ${Cost:F4}", saved, needed.Count, kind, budget.SpentUsd);
            if (last.StoppedByBudget || last.Error is not null) break;
        }
        return new Summary(code, kind, needed.Count, saved, failed, budget.InputTokens - input0, budget.OutputTokens - output0,
            budget.Cost(budget.InputTokens - input0, budget.OutputTokens - output0), last?.StoppedByBudget ?? false, last?.Error,
            budget.MaxUsd);
    }

    private static string Key(string lawSlug, string hash) => lawSlug + "|" + hash;

    /// <summary>Немецкие заголовки для общего перевода: по одному на одинаковый текст, с сокращением первого закона как подсказкой.</summary>
    private async Task<List<TitleSource>> CollectAsync(CancellationToken ct)
    {
        var slugs = await LawsInScopeAsync(options.Scope, ct);
        var norms = await db.Norms.AsNoTracking()
            .Where(n => n.Title != null && n.Title != "" && (slugs == null || slugs.Contains(n.Law.Slug)))
            .OrderBy(n => n.Law.Slug).ThenBy(n => n.Order)
            .Select(n => new { n.Title, n.Law.Abbreviation })
            .ToListAsync(ct);
        var sources = new Dictionary<string, TitleSource>();
        foreach (var n in norms)
        {
            var text = TitleTranslations.Normalize(n.Title!);
            if (IsRepealedMarker(text)) continue;
            sources.TryAdd(TitleTranslations.Hash(text), new TitleSource(text, n.Abbreviation));
        }
        if (options.IncludeLawTitles)
        {
            var laws = await db.Laws.AsNoTracking().Where(l => slugs == null || slugs.Contains(l.Slug)).Select(l => l.Title).ToListAsync(ct);
            foreach (var title in laws)
                sources.TryAdd(TitleTranslations.Hash(title), new TitleSource(TitleTranslations.Normalize(title), "Gesetz"));
        }
        return [.. sources.Values];
    }

    /// <summary>
    /// Заголовки норм законов из <see cref="TitleTranslationOptions.ContextScope"/> — по одному на закон и немецкий текст;
    /// подсказка — раздел оглавления («Buch 2 Recht der Schuldverhältnisse › … › Titel 9 Werkvertrag und ähnliche
    /// Verträge»; если тот же заголовок в законе в разных разделах — до двух разделов); в запросе — закон.
    /// </summary>
    private async Task<List<TitleSource>> CollectInLawContextAsync(CancellationToken ct)
    {
        var scope = options.ContextScope.Trim();
        if (scope == "" || scope.Equals("none", StringComparison.OrdinalIgnoreCase)) return [];
        var slugs = await LawsInScopeAsync(scope, ct);
        var laws = await db.Laws.AsNoTracking().Where(l => slugs == null || slugs.Contains(l.Slug))
            .Select(l => new { l.Id, l.Slug, l.Abbreviation, l.Title }).ToListAsync(ct);
        var lawIds = laws.Select(l => l.Id).ToList();
        var nodes = await db.StructureNodes.AsNoTracking().Where(n => lawIds.Contains(n.LawId))
            .Select(n => new { n.Id, n.ParentId, n.Designation, n.Title }).ToDictionaryAsync(n => n.Id, ct);
        var norms = await db.Norms.AsNoTracking()
            .Where(n => lawIds.Contains(n.LawId) && n.Title != null && n.Title != "")
            .OrderBy(n => n.LawId).ThenBy(n => n.Order)
            .Select(n => new { n.LawId, n.Title, n.StructureNodeId })
            .ToListAsync(ct);

        var paths = new Dictionary<int, string>();
        string PathOf(int nodeId)
        {
            if (paths.TryGetValue(nodeId, out var known)) return known;
            var parts = new List<string>();
            for (int? id = nodeId; id is { } current && nodes.TryGetValue(current, out var node) && parts.Count < 10; id = node.ParentId)
                parts.Insert(0, TitleTranslations.Normalize($"{node.Designation} {node.Title}"));
            return paths[nodeId] = string.Join(" › ", parts);
        }

        var result = new List<TitleSource>();
        foreach (var law in laws.OrderBy(l => l.Slug))
        {
            var statute = $"{law.Abbreviation} — {law.Title}";
            foreach (var group in norms.Where(n => n.LawId == law.Id)
                         .Select(n => (Text: TitleTranslations.Normalize(n.Title!), Path: n.StructureNodeId is { } id ? PathOf(id) : ""))
                         .Where(n => !IsRepealedMarker(n.Text))
                         .GroupBy(n => n.Text))
            {
                var sections = group.Select(n => n.Path).Where(p => p != "").Distinct().Take(2).ToList();
                var context = sections.Count > 0 ? string.Join(" / ", sections) : law.Abbreviation;
                result.Add(new TitleSource(group.Key, context, law.Slug, statute));
            }
        }
        return result;
    }

    /// <summary>
    /// Названия разделов оглавления законов из <see cref="TitleTranslationOptions.SectionScope"/> — по одному на закон и
    /// немецкий текст; подсказка — вышестоящие разделы и обозначение раздела («Buch 2 Recht der Schuldverhältnisse ›
    /// Abschnitt 8»), в запросе — закон. Тот же текст, что у заголовка нормы этого закона, переводится один раз.
    /// </summary>
    private async Task<List<TitleSource>> CollectSectionsAsync(CancellationToken ct)
    {
        var scope = options.SectionScope.Trim();
        if (scope == "" || scope.Equals("none", StringComparison.OrdinalIgnoreCase)) return [];
        var slugs = await LawsInScopeAsync(scope, ct);
        var laws = (await db.Laws.AsNoTracking().Where(l => slugs == null || slugs.Contains(l.Slug))
            .Select(l => new { l.Id, l.Slug, l.Abbreviation, l.Title }).ToListAsync(ct)).ToDictionary(l => l.Id);
        var nodes = await db.StructureNodes.AsNoTracking()
            .Where(n => slugs == null || slugs.Contains(n.Law.Slug))
            .OrderBy(n => n.LawId).ThenBy(n => n.Order)
            .Select(n => new { n.Id, n.LawId, n.ParentId, n.Designation, n.Title })
            .ToListAsync(ct);
        var byId = nodes.ToDictionary(n => n.Id);

        var result = new List<TitleSource>();
        var seen = new HashSet<(int, string)>();
        foreach (var node in nodes)
        {
            if (node.Title is null || !laws.TryGetValue(node.LawId, out var law)) continue;
            var text = TitleTranslations.Normalize(node.Title);
            if (text.Length == 0 || IsRepealedMarker(text) || !seen.Add((node.LawId, text))) continue;
            var parts = new List<string> { node.Designation };
            for (int? id = node.ParentId; id is { } current && byId.TryGetValue(current, out var parent) && parts.Count < 10; id = parent.ParentId)
                parts.Insert(0, TitleTranslations.Normalize($"{parent.Designation} {parent.Title}"));
            result.Add(new TitleSource(text, string.Join(" › ", parts), law.Slug, $"{law.Abbreviation} — {law.Title}"));
        }
        return result;
    }

    /// <summary>Законы области: Core — ядро консультации, Main — 36 главных, All — null (все).</summary>
    private async Task<List<string>?> LawsInScopeAsync(string scope, CancellationToken ct) => scope.Trim().ToLowerInvariant() switch
    {
        "core" => await db.Laws.Where(l => l.IsConsultationEnabled).Select(l => l.Slug).ToListAsync(ct),
        "main" => LawCatalog.MainLaws.ToList(),
        _ => null,
    };

    /// <summary>«(weggefallen)», «weggefallen» — не переводим.</summary>
    private static bool IsRepealedMarker(string text) =>
        text.Trim('(', ')', ' ').Equals("weggefallen", StringComparison.OrdinalIgnoreCase);

    private async Task<int> SaveAsync(string language, IEnumerable<(TitleSource Source, string Text)> translations, string model, CancellationToken ct,
        bool overwrite = false)
    {
        var list = translations.ToList();
        if (list.Count == 0) return 0;
        var now = DateTimeOffset.UtcNow;
        var hashes = list.Select(t => TitleTranslations.Hash(t.Source.Text)).Distinct().ToList();
        var rows = (await db.TitleTranslations.Where(t => t.LanguageCode == language && hashes.Contains(t.SourceHash)).ToListAsync(ct))
            .GroupBy(t => Key(t.LawSlug, t.SourceHash)).ToDictionary(g => g.Key, g => g.First());
        var existing = rows.Keys.ToHashSet();
        var added = 0;
        foreach (var (source, text) in list)
        {
            var hash = TitleTranslations.Hash(source.Text);
            if (overwrite && rows.TryGetValue(Key(source.LawSlug ?? "", hash), out var row))
            {
                // Перевод заново по правилу глоссария — заменить
                row.Text = text;
                row.Model = model;
                row.CreatedAt = now;
                row.IsReviewed = false;
                added++;
                continue;
            }
            if (!existing.Add(Key(source.LawSlug ?? "", hash))) continue;
            db.TitleTranslations.Add(new TitleTranslation
            {
                LanguageCode = language, SourceHash = hash, SourceText = source.Text, LawSlug = source.LawSlug ?? "", Text = text,
                Model = model, CreatedAt = now,
            });
            added++;
        }
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        return added;
    }

    private static IChatModel CreateModel(TitleTranslationOptions o) =>
        DependencyInjection.CreateModel(new ConsultationOptions
        {
            Provider = o.Provider,
            Model = o.Model,
            Effort = o.Effort,
            MaxAnswerTokens = 8000,
            Temperature = 0,
        });
}
