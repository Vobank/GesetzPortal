using System.Text.Json;
using System.Text.RegularExpressions;
using GesetzPortal.Infrastructure.Editorial;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Tests.Search;
using GesetzPortal.Tests.Translation;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace GesetzPortal.Tests.Editorial;

/// <summary>
/// Реестр сумм и ставок (D69): каждая цифра закона в текстах сайта связана с нормой; цифра без записи в реестре или
/// расхождение реестра с текстом — сборка не проходит; живая проверка — цифры совпадают с законами в базе.
/// </summary>
public class FigureRegistryTests(ITestOutputHelper output)
{
    private static readonly FigureRegistry Registry = FigureRegistry.Load();

    /// <summary>Файлы с текстами: имя в реестре, путь, массив записей, поле ключа.</summary>
    private static readonly (string Name, string Path, string? Array, string Key)[] Sources =
    [
        ("letters", "src/GesetzPortal.Infrastructure/Letters/letters.json", "letters", "key"),
        ("topics", "src/GesetzPortal.Infrastructure/Topics/topics.json", "topics", "slug"),
        ("test", "src/GesetzPortal.Infrastructure/Learning/einbuergerungstest.json", "questions", "id"),
        ("glossary", "src/GesetzPortal.Infrastructure/Glossary/glossary.json", null, "term"),
    ];

    private static readonly HashSet<string> NotText = ["refs", "norms", "norm", "source", "reviewed", "key", "slug", "id", "answer"];

    /// <summary>Записи текстов: «letters/mahnbescheid» → все суммы и ставки в ней (de, ru, образцы, пояснения).</summary>
    private static Dictionary<string, List<string>> TextAmounts()
    {
        var root = EditorialStore.FindRepositoryRoot(AppContext.BaseDirectory) ?? throw new InvalidOperationException("репозиторий не найден");
        var result = new Dictionary<string, List<string>>();
        foreach (var (name, path, array, key) in Sources)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, path)), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
            var items = array is null ? doc.RootElement : doc.RootElement.GetProperty(array);
            foreach (var item in items.EnumerateArray())
            {
                var amounts = new List<string>();
                Collect(item, amounts);
                result[$"{name}/{item.GetProperty(key).GetString()}"] = amounts;
            }
        }
        return result;
    }

    private static void Collect(JsonElement e, List<string> into)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in e.EnumerateObject()) if (!NotText.Contains(p.Name)) Collect(p.Value, into);
                break;
            case JsonValueKind.Array:
                foreach (var v in e.EnumerateArray()) Collect(v, into);
                break;
            case JsonValueKind.String:
                into.AddRange(FigureRegistry.Amounts(e.GetString()!));
                break;
        }
    }

    [Theory]
    [InlineData("Pflegeversicherung: 3,6 % plus 0,6 %", "3,6 %|0,6 %")]
    [InlineData("bis zu 25 000 Euro, mindestens 38,00 €", "25000 €|38 €")]
    [InlineData("штраф 1.000 евро и 5 процентов", "1000 €|5 %")]
    [InlineData("§ 31 Abs. 3 und 14 Tage", "")]
    public void Amounts_are_normalized(string text, string expected) =>
        Assert.Equal(expected, string.Join("|", FigureRegistry.Amounts(text)));

    [Fact]
    public void Registry_entries_are_well_formed()
    {
        Assert.NotEmpty(Registry.Figures);
        Assert.Equal(Registry.Figures.Count, Registry.Figures.Select(f => f.Id).Distinct().Count());
        var texts = TextAmounts();
        Assert.All(Registry.Figures, f =>
        {
            Assert.Matches(@"^[a-z0-9-]+$", f.Id);
            Assert.Matches(@"^\d+(,\d+)? (€|%)$", f.Value);
            Assert.False(string.IsNullOrWhiteSpace(f.What), f.Id);
            Assert.True(f.Source is not null ? f.Quote is { Length: > 0 } && f.External is null : f.External is { Length: > 0 } && f.NextCheck is not null,
                $"{f.Id}: нужна норма со словами из неё или внешний источник с датой проверки");
            if (f.Source is not null) Assert.Matches(@"^[a-z0-9-]+ [0-9a-z-]+( [0-9a-z]+)?$", f.Source);
            Assert.NotEmpty(f.Uses);
            Assert.All(f.Uses, u => Assert.True(texts.ContainsKey(u), $"{f.Id}: нет текста {u}"));
        });
        var ids = Registry.Figures.Select(f => f.Id).ToHashSet();
        Assert.All(Registry.Examples, e =>
        {
            Assert.True(texts.ContainsKey(e.Use), $"пример: нет текста {e.Use}");
            Assert.True(e.DependsOn is null || ids.Contains(e.DependsOn), $"пример {e.Use}: нет цифры {e.DependsOn}");
        });
    }

    // Новая цифра без нормы не попадёт в текст; изменение цифры в реестре не забудется в тексте (и наоборот)
    [Fact]
    public void Every_amount_in_texts_is_registered_and_every_registered_amount_is_in_its_text()
    {
        var texts = TextAmounts();
        var registered = Registry.Figures.SelectMany(f => f.Uses.Select(u => (u, f.Value)))
            .Concat(Registry.Examples.Select(e => (e.Use, e.Value))).ToHashSet();
        var missing = texts.SelectMany(t => t.Value.Distinct().Select(v => (t.Key, v))).Where(x => !registered.Contains(x))
            .Select(x => $"{x.Key}: {x.v}").ToList();
        Assert.True(missing.Count == 0, "Цифры без записи в реестре (Editorial/figures.json):\n" + string.Join("\n", missing));
        var stale = registered.Where(x => !texts[x.Item1].Contains(x.Item2)).Select(x => $"{x.Item1}: {x.Item2}").ToList();
        Assert.True(stale.Count == 0, "В реестре есть, в тексте нет:\n" + string.Join("\n", stale));
    }

    [Fact]
    public void Flagged_figures_hide_the_editorial_mark_of_their_texts()
    {
        var reviews = new EditorialReviews([
            new EditorialReview(AiContentKind.Letter, "mahnbescheid", "ru", "abc", new DateOnly(2026, 11, 8)),
            new EditorialReview(AiContentKind.Letter, "bescheid", "ru", "def", new DateOnly(2026, 11, 8)),
        ]);
        var flagged = FigureCheck.Texts([new FigureIssue("x", "38 €", "Gebühr", "новая редакция", ["letters/mahnbescheid"])]);
        var left = reviews.Without(flagged);
        Assert.Null(left.Find(AiContentKind.Letter, "mahnbescheid", "ru"));
        Assert.NotNull(left.Find(AiContentKind.Letter, "bescheid", "ru"));
        Assert.Equal((AiContentKind.Glossary, "Zwangsgeld"), FigureCheck.KindOf("glossary/Zwangsgeld"));
    }

    // Сверка с базой — так же, как после еженедельного импорта (и в обратную сторону: условия «проверить» срабатывают)
    [DbFact]
    public async Task Check_flags_changed_norms_missing_words_new_regulations_and_due_dates()
    {
        await using var db = Db();
        var check = new FigureCheck(db);
        var today = new DateOnly(2026, 11, 8);
        var fake = new FigureRegistry
        {
            CheckedOn = today,
            Figures =
            [
                new Figure("words", "999 €", "Test", ["letters/x"], Source: "gg 1 1", Quote: "999 Euro"),
                new Figure("missing", "1 €", "Test", ["letters/y"], Source: "gg 9999", Quote: "x"),
                new Figure("old-check", "1 €", "Test", ["letters/z"], Source: "gg 1 1", Quote: "Die Würde des Menschen ist unantastbar", CheckedOn: new DateOnly(1949, 5, 1)),
                new Figure("external", "2,9 %", "Test", ["letters/w"], External: "Bekanntmachung", NextCheck: today),
            ],
            Examples = [new FigureExample("letters/v", "12 €", "Beispiel", DependsOn: "words")],
        };
        var issues = (await check.CheckAsync(fake, today, CancellationToken.None)).ToDictionary(i => i.FigureId);
        Assert.Contains("нет слов", issues["words"].Reason);
        Assert.Contains("letters/v", issues["words"].Uses);
        Assert.Contains("не найдена", issues["missing"].Reason);
        Assert.Contains("новая редакция", issues["old-check"].Reason);
        Assert.Contains("срок проверки", issues["external"].Reason);
    }

    /// <summary>Живая проверка: все цифры реестра совпадают с текущими законами в базе (то же, что после импорта).</summary>
    [SearchQualityFact]
    public async Task All_registered_figures_match_the_laws_in_the_database()
    {
        await using var db = Db();
        var issues = await new FigureCheck(db).CheckAsync(Registry, DateOnly.FromDateTime(DateTime.Today), CancellationToken.None);
        foreach (var i in issues) output.WriteLine($"{i.Value} ({i.What}): {i.Reason} — {string.Join(", ", i.Uses)}");
        output.WriteLine($"цифр в реестре: {Registry.Figures.Count}, примеров: {Registry.Examples.Count}, проверить: {issues.Count}");
        Assert.True(issues.Count == 0, string.Join("\n", issues.Select(i => $"{i.FigureId}: {i.Reason}")));
    }

    private static GesetzPortalDbContext Db() => new(new DbContextOptionsBuilder<GesetzPortalDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me", n => n.UseVector()).Options);
}
