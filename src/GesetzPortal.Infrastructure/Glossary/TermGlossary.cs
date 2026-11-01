using System.Text.Json;
using System.Text.RegularExpressions;
using GesetzPortal.Core.Glossary;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Glossary;

/// <summary>Запись файла юридического глоссария (glossary.json, решение Q16).</summary>
/// <param name="Norm">Основная норма «закон/номер»; null — общий термин без одной нормы («Kündigung»).</param>
public sealed record GlossaryFileEntry(
    string Term,
    string? Norm,
    string Definition,
    IReadOnlyDictionary<string, GlossaryFileTranslation> Translations,
    bool Reviewed = false);

/// <param name="Source">"BMJ" — сверено с официальным переводом закона; "draft" — черновик Claude Code.</param>
public sealed record GlossaryFileTranslation(string Text, string? Note = null, string? Source = null, bool? Reviewed = null);

public sealed record GlossarySyncTermsResult(int Terms, int Translations, IReadOnlyList<string> MissingNorms);

/// <summary>Термин глоссария для консультации: перевод на язык вопроса.</summary>
public sealed record GlossaryTerm(string Term, int? PrimaryNormId, IReadOnlyDictionary<string, GlossaryTranslation> Translations);

public sealed record GlossaryTranslation(string Text, string? Note, bool IsReviewed);

/// <summary>Перевод термина, выбранный для запроса к модели.</summary>
public sealed record SelectedTerm(string Term, string Translation, string? Note);

/// <summary>
/// Юридический глоссарий (решения D7, Q16): файл <c>Glossary/glossary.json</c> (встроен в сборку) → таблицы
/// LegalTerms / LegalTermTranslations. Термин ищется по адресу (slug) — тот же, что у словаря синонимов, поэтому
/// «Mietsicherheit» из обоих файлов — одна запись. Файл — источник истины: переводы заменяются целиком,
/// у терминов, которых в файле нет, определение и переводы удаляются (слова словаря синонимов не трогаются).
/// Запускать после <see cref="GlossarySync.SyncAsync"/>: основная норма из глоссария главнее первой нормы словаря.
/// </summary>
public sealed class TermGlossarySync(GesetzPortalDbContext db, TimeProvider time)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    public static IReadOnlyList<GlossaryFileEntry> LoadEmbedded()
    {
        var assembly = typeof(TermGlossarySync).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("glossary.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name)!;
        return JsonSerializer.Deserialize<List<GlossaryFileEntry>>(stream, Json) ?? [];
    }

    public async Task<GlossarySyncTermsResult> SyncAsync(IReadOnlyList<GlossaryFileEntry> entries, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var missing = new List<string>();
        var terms = await db.LegalTerms.Include(t => t.Translations).ToListAsync(ct);
        var inFile = new HashSet<string>(StringComparer.Ordinal);
        var translations = 0;

        foreach (var e in entries)
        {
            var slug = GlossarySync.Slugify(e.Term);
            if (!inFile.Add(slug)) throw new InvalidOperationException($"Термин глоссария повторяется: {e.Term}");

            var term = terms.FirstOrDefault(t => t.Slug == slug);
            if (term is null)
            {
                term = new LegalTerm { Term = e.Term, Slug = slug };
                db.LegalTerms.Add(term);
                terms.Add(term);
            }
            term.Definition = e.Definition;

            if (e.Norm is { } key)
            {
                var normId = await FindNormAsync(key, ct);
                if (normId is null) missing.Add(key);
                else term.PrimaryNormId = normId;
            }

            term.Translations.Clear();
            foreach (var (lang, t) in e.Translations)
            {
                term.Translations.Add(new LegalTermTranslation
                {
                    LanguageCode = lang,
                    Translation = t.Text.Trim(),
                    Explanation = t.Note,
                    IsReviewed = t.Reviewed ?? e.Reviewed,
                    UpdatedAt = now,
                });
                translations++;
            }
        }

        // Термины, которых нет в файле (только из словаря синонимов): без определения и переводов
        foreach (var t in terms.Where(t => !inFile.Contains(t.Slug)))
        {
            t.Definition = null;
            t.Translations.Clear();
        }

        await db.SaveChangesAsync(ct);
        return new GlossarySyncTermsResult(entries.Count, translations, missing);
    }

    private async Task<int?> FindNormAsync(string key, CancellationToken ct)
    {
        var slash = key.LastIndexOf('/');
        if (slash <= 0) throw new FormatException($"Норма глоссария должна быть «закон/номер»: «{key}»");
        var (law, number) = (key[..slash], key[(slash + 1)..]);
        return await db.Norms.AsNoTracking()
            .Where(n => n.Law.Slug == law && n.Number == number && n.Kind != NormKind.Preamble
                && n.Versions.Any(v => v.ValidTo == null && !v.IsRepealed))
            .Select(n => (int?)n.Id)
            .FirstOrDefaultAsync(ct);
    }
}

/// <summary>
/// Глоссарий из базы для консультации (кэш 10 минут — меняется только импортёром) и выбор терминов для запроса:
/// термин попадает в запрос, если его основная норма среди показанных модели или сам термин встречается в их тексте.
/// </summary>
public sealed class TermGlossary
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(10);
    private IReadOnlyList<GlossaryTerm>? _terms;
    private DateTimeOffset _loadedAt;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<IReadOnlyList<GlossaryTerm>> GetAsync(GesetzPortalDbContext db, CancellationToken ct)
    {
        if (_terms is not null && DateTimeOffset.UtcNow - _loadedAt < CacheFor) return _terms;
        await _lock.WaitAsync(ct);
        try
        {
            if (_terms is not null && DateTimeOffset.UtcNow - _loadedAt < CacheFor) return _terms;
            var rows = await db.LegalTerms.AsNoTracking()
                .Where(t => t.Translations.Any())
                .Select(t => new
                {
                    t.Term, t.PrimaryNormId,
                    Translations = t.Translations.Select(x => new { x.LanguageCode, x.Translation, x.Explanation, x.IsReviewed }).ToList(),
                })
                .ToListAsync(ct);
            _terms = rows.Select(r => new GlossaryTerm(r.Term, r.PrimaryNormId,
                    r.Translations.ToDictionary(x => x.LanguageCode, x => new GlossaryTranslation(x.Translation, x.Explanation, x.IsReviewed))))
                .ToList();
            _loadedAt = DateTimeOffset.UtcNow;
            return _terms;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Термины для запроса к модели на языке <paramref name="language"/>: сначала те, чья основная норма показана,
    /// затем найденные в тексте норм (по порядку появления), не больше <paramref name="max"/>. Немецкому вопросу
    /// переводы не нужны — пустой список.
    /// </summary>
    public static IReadOnlyList<SelectedTerm> Select(IReadOnlyList<GlossaryTerm> terms,
        IReadOnlyList<(int NormId, string Text)> norms, string? language, int max)
    {
        if (language is null or "de" || max <= 0) return [];
        var normIds = norms.Select(n => n.NormId).ToHashSet();
        var text = string.Join("\n", norms.Select(n => n.Text));

        return terms
            .Where(t => t.Translations.ContainsKey(language))
            .Select(t => (Term: t, Position: t.PrimaryNormId is { } id && normIds.Contains(id) ? -1 : Position(text, t.Term)))
            .Where(x => x.Position != int.MaxValue)
            .OrderBy(x => x.Position)
            .Take(max)
            .Select(x => new SelectedTerm(x.Term.Term, x.Term.Translations[language].Text, x.Term.Translations[language].Note))
            .ToList();
    }

    /// <summary>Первое появление термина в тексте с начала слова, без регистра («Kündigung», «Kündigungsfrist»).</summary>
    private static int Position(string text, string term)
    {
        var m = Regex.Match(text, @"(?<![\p{L}\p{N}])" + Regex.Escape(term), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return m.Success ? m.Index : int.MaxValue;
    }
}
