using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GesetzPortal.Core.Glossary;
using GesetzPortal.Core.Laws;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Glossary;

/// <summary>Запись файла словаря синонимов (synonyms.json).</summary>
public sealed record SynonymFileEntry(
    string Term,
    IReadOnlyList<string> Norms,
    IReadOnlyList<SynonymFileAlias> Aliases,
    bool Reviewed = false);

/// <param name="Lang">Код языка сайта.</param>
public sealed record SynonymFileAlias(string Text, string Lang, AliasKind Kind, string? Note = null, bool? Reviewed = null);

/// <summary>Итог синхронизации: сколько записано и какие нормы из файла не нашлись в базе.</summary>
public sealed record GlossarySyncResult(int Terms, int Aliases, int Norms, IReadOnlyList<string> MissingNorms);

/// <summary>
/// Словарь синонимов (решение Q14) хранится в файле <c>Glossary/synonyms.json</c> (встроен в сборку):
/// его удобно проверять и править. Импортёр переносит файл в базу: термины по адресу (slug), а их слова
/// и нормы-якоря полностью заменяются содержимым файла. Нормы указываются как «закон/номер»: "bgb/536".
/// Записи, составленные Claude Code, помечены <c>reviewed: false</c>.
/// </summary>
public sealed class GlossarySync(GesetzPortalDbContext db, TimeProvider time)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Файл словаря, встроенный в сборку Infrastructure.</summary>
    public static IReadOnlyList<SynonymFileEntry> LoadEmbedded()
    {
        var assembly = typeof(GlossarySync).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith("synonyms.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name)!;
        return Parse(stream);
    }

    public static IReadOnlyList<SynonymFileEntry> Parse(Stream stream) =>
        JsonSerializer.Deserialize<List<SynonymFileEntry>>(stream, Json) ?? [];

    public async Task<GlossarySyncResult> SyncAsync(IReadOnlyList<SynonymFileEntry> entries, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var missing = new List<string>();

        // «закон/номер» → Id действующей нормы
        var keys = entries.SelectMany(e => e.Norms).Distinct().ToList();
        var normIds = new Dictionary<string, int>();
        foreach (var key in keys)
        {
            var (slug, number) = SplitKey(key);
            var id = await db.Norms.AsNoTracking()
                // Не только параграфы: таблица штрафов за скорость — приложение BKatV («bkatv/anhang»)
                .Where(n => n.Law.Slug == slug && n.Number == number
                    && n.Kind != NormKind.Preamble
                    && n.Versions.Any(v => v.ValidTo == null && !v.IsRepealed))
                .Select(n => (int?)n.Id)
                .FirstOrDefaultAsync(ct);
            if (id is { } normId) normIds[key] = normId; else missing.Add(key);
        }

        // Одно слово на одном языке — только у одного термина (уникальный индекс в базе)
        var duplicates = entries.SelectMany(e => e.Aliases)
            .GroupBy(a => (SynonymMatcherKey(a.Text), a.Lang))
            .Where(g => g.Count() > 1).Select(g => $"{g.First().Text} ({g.Key.Lang})").ToList();
        if (duplicates.Count > 0)
            throw new InvalidOperationException($"В словаре повторяются слова: {string.Join(", ", duplicates)}");

        // Сначала старые слова и нормы удаляются (отдельным сохранением — иначе новые записи с тем же
        // словом столкнутся со старыми на уникальном индексе), затем записываются из файла
        var terms = await db.LegalTerms.Include(t => t.Aliases).Include(t => t.Norms).AsSplitQuery().ToListAsync(ct);
        foreach (var t in terms)
        {
            t.Aliases.Clear();
            t.Norms.Clear();
        }
        await db.SaveChangesAsync(ct);

        int aliasCount = 0, normCount = 0;
        foreach (var e in entries)
        {
            var slug = Slugify(e.Term);
            var term = terms.FirstOrDefault(t => t.Slug == slug);
            if (term is null)
            {
                term = new LegalTerm { Term = e.Term, Slug = slug };
                db.LegalTerms.Add(term);
                terms.Add(term);
            }

            foreach (var a in e.Aliases)
            {
                term.Aliases.Add(new LegalTermAlias
                {
                    Text = a.Text.Trim(),
                    LanguageCode = a.Lang,
                    Kind = a.Kind,
                    Note = a.Note,
                    IsReviewed = a.Reviewed ?? e.Reviewed,
                    UpdatedAt = now,
                });
                aliasCount++;
            }

            var order = 0;
            foreach (var key in e.Norms)
            {
                if (!normIds.TryGetValue(key, out var normId)) continue;
                term.Norms.Add(new LegalTermNorm { NormId = normId, Order = order++ });
                normCount++;
            }
            term.PrimaryNormId = term.Norms.FirstOrDefault()?.NormId;
        }

        await db.SaveChangesAsync(ct);
        return new GlossarySyncResult(entries.Count, aliasCount, normCount, missing);
    }

    private static string SynonymMatcherKey(string text) => text.Trim().ToLowerInvariant();

    private static (string Slug, string Number) SplitKey(string key)
    {
        var slash = key.LastIndexOf('/');
        if (slash <= 0) throw new FormatException($"Норма словаря должна быть «закон/номер»: «{key}»");
        return (key[..slash], key[(slash + 1)..]);
    }

    /// <summary>"Grundsicherungsgeld" → "grundsicherungsgeld", "Mietsicherheit (Kaution)" → "mietsicherheit-kaution".</summary>
    public static string Slugify(string term)
    {
        var sb = new StringBuilder();
        foreach (var c in term.ToLowerInvariant())
        {
            switch (c)
            {
                case 'ä': sb.Append("ae"); break;
                case 'ö': sb.Append("oe"); break;
                case 'ü': sb.Append("ue"); break;
                case 'ß': sb.Append("ss"); break;
                default:
                    if (char.IsAsciiLetterOrDigit(c)) sb.Append(c);
                    else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
                    break;
            }
        }
        return sb.ToString().Trim('-');
    }
}
