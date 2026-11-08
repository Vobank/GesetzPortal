using System.Text.Json;
using System.Text.RegularExpressions;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Editorial;

/// <summary>
/// Сумма или ставка в текстах сайта, которую задаёт закон (D69, 08.11.2026): значение, норма-источник и слова из нормы,
/// откуда цифра, — или источник вне базы с датой следующей проверки. <see cref="Uses"/> — где цифра стоит:
/// «letters/&lt;ключ письма&gt;», «topics/&lt;тема&gt;», «test/&lt;вопрос&gt;», «glossary/&lt;термин&gt;».
/// </summary>
public sealed record Figure(
    string Id,
    string Value,
    string What,
    IReadOnlyList<string> Uses,
    string? Source = null,
    string? Quote = null,
    string? Watch = null,
    string? External = null,
    DateOnly? NextCheck = null,
    DateOnly? CheckedOn = null);

/// <summary>Цифра в тексте, которую закон не задаёт (условная сумма в образце, пример расчёта); может зависеть от цифры закона.</summary>
public sealed record FigureExample(string Use, string Value, string Why, string? DependsOn = null);

/// <summary>Что не так с цифрой после импорта законов: причина и тексты, где она стоит (включая зависящие примеры).</summary>
public sealed record FigureIssue(string FigureId, string Value, string What, string Reason, IReadOnlyList<string> Uses);

/// <summary>
/// Реестр сумм и ставок (<c>Editorial/figures.json</c>, предложение <c>docs/proposal-figures-2026-11.md</c>, «да» владельца
/// 08.11.2026). Тексты не меняются по виду — связь «место в тексте ↔ цифра ↔ норма» хранится здесь. Проверка
/// (<see cref="FigureCheck"/>) после еженедельного импорта отмечает «проверить»; тест не пускает цифру без записи в реестре.
/// </summary>
public sealed partial class FigureRegistry
{
    public DateOnly CheckedOn { get; init; }
    public IReadOnlyList<Figure> Figures { get; init; } = [];
    public IReadOnlyList<FigureExample> Examples { get; init; } = [];

    private static readonly Lazy<FigureRegistry> Embedded = new(() =>
    {
        using var stream = typeof(FigureRegistry).Assembly.GetManifestResourceStream("GesetzPortal.Infrastructure.Editorial.figures.json")
            ?? throw new InvalidOperationException("figures.json не найден в сборке");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    });

    public static FigureRegistry Load() => Embedded.Value;

    public static FigureRegistry Parse(string json) =>
        JsonSerializer.Deserialize<FigureRegistry>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
        }) ?? new FigureRegistry();

    /// <summary>Дата сверки цифры: своя или общая для реестра.</summary>
    public DateOnly CheckedOnFor(Figure f) => f.CheckedOn ?? CheckedOn;

    /// <summary>
    /// Суммы и ставки в тексте — в виде реестра: «3,6 %», «25000 €», «38 €» (разделители тысяч убраны, «,00» убрано).
    /// Евро: «€», «Euro», «EUR», «евро»; проценты: «%», «Prozent», «процент…».
    /// </summary>
    public static IEnumerable<string> Amounts(string text)
    {
        foreach (Match m in AmountRegex().Matches(text))
        {
            var value = Regex.Replace(m.Groups[1].Value, @"[ .  ]", "");
            var frac = m.Groups[2].Value.TrimEnd('0');
            if (frac.Length > 0) value += "," + frac;
            var unit = m.Groups[3].Value;
            yield return value + (unit.StartsWith('%') || unit.StartsWith("Prozent", StringComparison.OrdinalIgnoreCase)
                || unit.StartsWith("процент", StringComparison.OrdinalIgnoreCase) ? " %" : " €");
        }
    }

    [GeneratedRegex(@"(?<![\d,.])(\d{1,3}(?:[ .  ]\d{3})+|\d+)(?:,(\d+))?\s?(€|Euro|EUR|евро|Prozent|%|процент\w*)", RegexOptions.IgnoreCase)]
    private static partial Regex AmountRegex();
}

/// <summary>
/// Сверка реестра с базой законов: норма-источник есть; нет её редакции новее даты сверки (в том числе будущей); слова-
/// источник ещё стоят в последней редакции; нет более нового ежегодного постановления (<see cref="Figure.Watch"/>); для
/// источников вне базы — не наступила дата проверки.
/// </summary>
public sealed class FigureCheck(GesetzPortalDbContext db)
{
    public async Task<IReadOnlyList<FigureIssue>> CheckAsync(FigureRegistry registry, DateOnly today, CancellationToken ct)
    {
        var issues = new List<FigureIssue>();
        var sources = registry.Figures.Where(f => f.Source is not null).Select(f => Parse(f.Source!)).ToList();
        var slugs = sources.Select(s => s.Law).Distinct().ToList();
        var numbers = sources.Select(s => s.Number).Distinct().ToList();
        var versions = await db.NormVersions.AsNoTracking()
            .Where(v => slugs.Contains(v.Norm.Law.Slug) && v.Norm.Number != null && numbers.Contains(v.Norm.Number))
            .Select(v => new { Law = v.Norm.Law.Slug, Number = v.Norm.Number!, v.Id, v.ValidFrom, v.ValidTo })
            .ToListAsync(ct);
        var latestIds = versions.Where(v => v.ValidTo == null).Select(v => v.Id).ToList();
        var texts = await db.Subsections.AsNoTracking().Where(s => latestIds.Contains(s.NormVersionId))
            .Select(s => new { s.NormVersionId, s.Number, s.Order, s.Text }).ToListAsync(ct);
        var watched = registry.Figures.Where(f => f.Watch is not null).Select(f => f.Watch!).Distinct().ToList();
        var watchedLaws = new List<string>();
        foreach (var prefix in watched)
            watchedLaws.AddRange(await db.Laws.AsNoTracking().Where(l => l.Slug.StartsWith(prefix)).Select(l => l.Slug).ToListAsync(ct));

        foreach (var f in registry.Figures)
        {
            string? reason = null;
            if (f.Source is { } source)
            {
                var s = Parse(source);
                var mine = versions.Where(v => v.Law == s.Law && v.Number == s.Number).ToList();
                var latest = mine.FirstOrDefault(v => v.ValidTo == null);
                var checkedOn = registry.CheckedOnFor(f);
                if (latest is null) reason = $"норма {source} не найдена";
                else if (mine.Where(v => v.ValidFrom > checkedOn).MaxBy(v => v.ValidFrom) is { } newer)
                    reason = $"новая редакция нормы с {newer.ValidFrom:dd.MM.yyyy}";
                else
                {
                    var text = string.Join(" ", texts.Where(t => t.NormVersionId == latest.Id && (s.Absatz is null || t.Number == s.Absatz))
                        .OrderBy(t => t.Order).Select(t => t.Text));
                    if (!Squash(text).Contains(Squash(f.Quote ?? ""), StringComparison.Ordinal))
                        reason = $"в норме больше нет слов «{f.Quote}»";
                }
                if (reason is null && f.Watch is { } prefix
                    && watchedLaws.Where(l => l.StartsWith(prefix, StringComparison.Ordinal)).Max(StringComparer.Ordinal) is { } newest
                    && string.CompareOrdinal(newest, s.Law) > 0)
                    reason = $"вышло новое постановление {newest}";
            }
            else if (f.NextCheck is { } next && next <= today)
                reason = $"срок проверки {next:dd.MM.yyyy} ({f.External})";

            if (reason is not null)
                issues.Add(new FigureIssue(f.Id, f.Value, f.What, reason,
                    [.. f.Uses, .. registry.Examples.Where(e => e.DependsOn == f.Id).Select(e => e.Use)]));
        }
        return issues;
    }

    /// <summary>Тексты сайта (вид, ключ) с цифрой, которую надо проверить: у них снимается пометка «проверено редакцией».</summary>
    public static IReadOnlySet<(string Kind, string Id)> Texts(IEnumerable<FigureIssue> issues) =>
        issues.SelectMany(i => i.Uses).Select(KindOf).OfType<(string, string)>().ToHashSet();

    /// <summary>«letters/mahnbescheid» → (letter, mahnbescheid).</summary>
    public static (string Kind, string Id)? KindOf(string use)
    {
        var slash = use.IndexOf('/');
        if (slash <= 0) return null;
        var kind = use[..slash] switch
        {
            "letters" => AiContentKind.Letter,
            "topics" => AiContentKind.Topic,
            "test" => AiContentKind.TestExplanation,
            "glossary" => AiContentKind.Glossary,
            _ => null,
        };
        return kind is null ? null : (kind, use[(slash + 1)..]);
    }

    public static (string Law, string Number, string? Absatz) Parse(string source)
    {
        var parts = source.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return (parts[0], parts[1], parts.Length > 2 ? parts[2] : null);
    }

    private static string Squash(string s) => Regex.Replace(s, @"\s+", " ").Trim();
}
