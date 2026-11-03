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
/// Перевод заголовков, которых ещё нет в базе (Q22): заголовки норм законов из <see cref="TitleTranslationOptions.Scope"/>
/// и названия законов. Повторный запуск переводит только новое — так при ежедневном импорте автоматически переводятся
/// новые и изменённые заголовки (изменённый заголовок — это новый немецкий текст).
/// </summary>
public sealed class TitleTranslationSync(GesetzPortalDbContext db, TitleTranslationOptions options, ILogger<TitleTranslationSync> logger,
    Func<TitleTranslationOptions, IChatModel>? createModel = null)
{
    /// <summary>Итог для отчёта: сколько было нужно, сколько переведено, токены и стоимость по ответам API.</summary>
    public sealed record Summary(string Language, int Needed, int Translated, int Failed, long InputTokens, long OutputTokens,
        decimal CostUsd, bool StoppedByBudget, string? Error);

    public async Task<IReadOnlyList<Summary>> RunAsync(CancellationToken ct, decimal? maxCostUsd = null)
    {
        var budget = new TranslationBudget(maxCostUsd ?? options.MaxCostUsd, options.InputPricePerMTok, options.OutputPricePerMTok);
        var model = (createModel ?? CreateModel)(options);
        var translator = new TitleTranslator(model, options, budget);
        var sources = await CollectAsync(ct);
        var result = new List<Summary>();

        foreach (var code in options.Languages)
        {
            if (!SupportedLanguages.TryGet(code, out var language) || code == "de") continue;
            var existing = (await db.TitleTranslations.AsNoTracking().Where(t => t.LanguageCode == code)
                .Select(t => t.SourceHash).ToListAsync(ct)).ToHashSet();
            var needed = sources.Where(s => !existing.Contains(TitleTranslations.Hash(s.Text))).ToList();
            logger.LogInformation("Перевод заголовков на {Lang}: нужно {Count} (уже есть {Existing})", code, needed.Count, existing.Count);

            long input0 = budget.InputTokens, output0 = budget.OutputTokens;
            var saved = 0;
            var failed = 0;
            TranslationRun? last = null;
            // Порциями по 2 000: переведённое сохраняется по ходу, остановка по пределу ничего не теряет
            foreach (var part in needed.Chunk(2000))
            {
                last = await translator.TranslateAsync(part, language, ct);
                saved += await SaveAsync(code, last.Translations, translator.ModelName, ct);
                failed += last.Failed.Count;
                foreach (var r in last.Rejected ?? [])
                    logger.LogWarning("Перевод не прошёл проверку: {Reason} — {Count} раз; примеры: {Examples}", r.Reason, r.Count,
                        string.Join(" | ", r.Examples));
                logger.LogInformation("Переведено {Saved} из {Needed}, стоимость ${Cost:F4}", saved, needed.Count, budget.SpentUsd);
                if (last.StoppedByBudget || last.Error is not null) break;
            }
            result.Add(new Summary(code, needed.Count, saved, failed, budget.InputTokens - input0, budget.OutputTokens - output0,
                budget.Cost(budget.InputTokens - input0, budget.OutputTokens - output0), last?.StoppedByBudget ?? false, last?.Error));
            if (last is { StoppedByBudget: true } or { Error: not null }) break;
        }
        return result;
    }

    /// <summary>Немецкие заголовки для перевода: по одному на одинаковый текст, с сокращением первого закона как подсказкой.</summary>
    private async Task<List<TitleSource>> CollectAsync(CancellationToken ct)
    {
        var slugs = options.Scope.Trim().ToLowerInvariant() switch
        {
            "core" => await db.Laws.Where(l => l.IsConsultationEnabled).Select(l => l.Slug).ToListAsync(ct),
            "main" => LawCatalog.MainLaws.ToList(),
            _ => null,
        };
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

    /// <summary>«(weggefallen)», «weggefallen» — не переводим.</summary>
    private static bool IsRepealedMarker(string text) =>
        text.Trim('(', ')', ' ').Equals("weggefallen", StringComparison.OrdinalIgnoreCase);

    private async Task<int> SaveAsync(string language, IReadOnlyDictionary<string, string> translations, string model, CancellationToken ct)
    {
        if (translations.Count == 0) return 0;
        var now = DateTimeOffset.UtcNow;
        var hashes = translations.Keys.Select(TitleTranslations.Hash).ToList();
        var existing = (await db.TitleTranslations.Where(t => t.LanguageCode == language && hashes.Contains(t.SourceHash))
            .Select(t => t.SourceHash).ToListAsync(ct)).ToHashSet();
        var added = 0;
        foreach (var (source, text) in translations)
        {
            var hash = TitleTranslations.Hash(source);
            if (!existing.Add(hash)) continue;
            db.TitleTranslations.Add(new TitleTranslation
            {
                LanguageCode = language, SourceHash = hash, SourceText = source, Text = text, Model = model, CreatedAt = now,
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
