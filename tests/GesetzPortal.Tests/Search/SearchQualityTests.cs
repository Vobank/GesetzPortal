using System.Text;
using System.Text.Json;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit.Abstractions;

namespace GesetzPortal.Tests.Search;

/// <summary>
/// Запускается только по требованию: нужны база с законами ядра и Ollama с bge-m3.
/// <code>
/// $env:GESETZPORTAL_SEARCH_EVAL = "1"
/// dotnet test GesetzPortal.slnx --filter Category=SearchQuality
/// </code>
/// Отчёт (Markdown) — в файл из GESETZPORTAL_SEARCH_REPORT, если переменная задана.
/// </summary>
public sealed class SearchQualityFactAttribute : FactAttribute
{
    public SearchQualityFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_SEARCH_EVAL") != "1")
            Skip = "Проверка качества поиска: нужны база и Ollama (GESETZPORTAL_SEARCH_EVAL=1).";
    }
}

[Trait("Category", "SearchQuality")]
public class SearchQualityTests(ITestOutputHelper output)
{
    /// <summary>
    /// Нижняя граница доли вопросов, у которых ожидаемая норма в первых пяти результатах (гибридный поиск).
    /// Замер 01.11.2026: вместе 25 из 30 (83 %), по смыслу 26, по словам 2. Порог с запасом — тест ловит ухудшение.
    /// </summary>
    public const double MinimumTop5 = 0.75;

    private sealed record Question(string Id, string Lang, string Question_, string[] Expected);

    /// <summary>
    /// Нижняя граница для 10 вопросов о законах вне ядра (минимальная зарплата, Elterngeld, права, патент …), поиск
    /// по всем законам: «вес» важных законов (S11) не должен задавить узкие, когда спрашивают именно о них.
    /// Замер 02.11.2026: без веса 8 из 10, с весом 0,15 — 9 из 10.
    /// </summary>
    public const double MinimumOutsideCoreTop5 = 0.7;

    private static IReadOnlyList<Question> LoadQuestions(string file = "search-questions.json")
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Search", file);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.EnumerateArray()
            .Select(e => new Question(
                e.GetProperty("id").GetString()!,
                e.GetProperty("lang").GetString()!,
                e.GetProperty("question").GetString()!,
                e.GetProperty("expected").EnumerateArray().Select(x => x.GetString()!).ToArray()))
            .ToList();
    }

    private static (GesetzPortalDbContext Db, LawSearch Search) CreateSearch()
    {
        var connection = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
        var db = new GesetzPortalDbContext(new DbContextOptionsBuilder<GesetzPortalDbContext>()
            .UseNpgsql(connection, npgsql => npgsql.UseVector())
            .Options);
        var options = new EmbeddingOptions();
        var client = new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(options), options);
        var searchOptions = new SearchOptions
        {
            UseSynonyms = Environment.GetEnvironmentVariable("GESETZPORTAL_SYNONYMS") is not ("0" or "false"),
            LawImportanceWeight = ImportanceWeight(),
            // GESETZPORTAL_MAIN_BLOCK = WithinPage | AllCandidates — главные законы блоком сверху
            MainLawsBlock = Enum.TryParse<MainLawsBlock>(Environment.GetEnvironmentVariable("GESETZPORTAL_MAIN_BLOCK"), true, out var b)
                ? b : new SearchOptions().MainLawsBlock,
        };
        return (db, new LawSearch(db, client, options, searchOptions, new SynonymDictionary(), NullLogger<LawSearch>.Instance));
    }

    /// <summary>GESETZPORTAL_SEARCH_LIMIT — сколько результатов просить у поиска (страница сайта — 20); по умолчанию 5.</summary>
    private static int PageLimit() =>
        int.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_SEARCH_LIMIT"), out var l) ? l : 5;

    /// <summary>GESETZPORTAL_IMPORTANCE=&lt;вес&gt; — «вес» законов по ссылкам (S11); иначе — как на сайте по умолчанию.</summary>
    private static double ImportanceWeight() =>
        double.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_IMPORTANCE"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var w)
            ? w : new SearchOptions().LawImportanceWeight;

    [SearchQualityFact]
    public async Task Expected_norm_is_in_top_five_for_most_questions()
    {
        var questions = LoadQuestions();
        var (db, search) = CreateSearch();
        await using var _ = db;

        var report = new StringBuilder();
        report.AppendLine("| № | Язык | Вопрос | Ожидается | Слова | Смысл | Вместе | Первые 5 (вместе) |");
        report.AppendLine("|---|---|---|---|---|---|---|---|");

        var totals = new Dictionary<SearchSources, int> { [SearchSources.Text] = 0, [SearchSources.Meaning] = 0, [SearchSources.All] = 0 };
        var byLanguage = new Dictionary<string, (int Hits, int Count)>();

        // GESETZPORTAL_SEARCH_SCOPE=core — только законы ядра, как в консультации (S3a); иначе — все законы, как на сайте
        var scope = Environment.GetEnvironmentVariable("GESETZPORTAL_SEARCH_SCOPE") is "core" ? SearchScope.ConsultationCore : SearchScope.AllLaws;
        report.Insert(0, $"Поиск: {(scope == SearchScope.ConsultationCore ? "только ядро консультации" : $"все законы, вес законов {ImportanceWeight().ToString(System.Globalization.CultureInfo.InvariantCulture)}")}.{Environment.NewLine}{Environment.NewLine}");

        foreach (var q in questions)
        {
            var ranks = new Dictionary<SearchSources, int?>();
            IReadOnlyList<string> topAll = [];
            foreach (var sources in new[] { SearchSources.Text, SearchSources.Meaning, SearchSources.All })
            {
                // Первые 5 из страницы в PageLimit() результатов: с главными законами блоком (WithinPage) это не одно и то же
                var result = await search.SearchAsync(q.Question_, PageLimit(), CancellationToken.None, sources, scope);
                // Как раньше при 5 результатах: первые 5 найденных, затем нормы словаря
                var shown = result.Hits.Where(h => !h.BySynonym).Take(5).Concat(result.Hits.Where(h => h.BySynonym)).ToList();
                var keys = shown.Select(h => $"{h.LawSlug}/{h.Segment}").ToList();
                var index = keys.FindIndex(k => q.Expected.Contains(k));
                ranks[sources] = index >= 0 ? index + 1 : null;
                if (index >= 0) totals[sources]++;
                if (sources == SearchSources.All) topAll = shown.Select(h => h.Citation.ToString()).ToList();
            }

            var (h, c) = byLanguage.GetValueOrDefault(q.Lang);
            byLanguage[q.Lang] = (h + (ranks[SearchSources.All] is null ? 0 : 1), c + 1);

            static string Mark(int? rank) => rank is { } r ? $"✓ {r}" : "✗";
            report.AppendLine($"| {q.Id} | {q.Lang} | {q.Question_} | {string.Join(", ", q.Expected)} | " +
                $"{Mark(ranks[SearchSources.Text])} | {Mark(ranks[SearchSources.Meaning])} | {Mark(ranks[SearchSources.All])} | " +
                $"{string.Join("; ", topAll)} |");
        }

        report.AppendLine();
        report.AppendLine($"В первых пяти: слова — {totals[SearchSources.Text]} из {questions.Count}, " +
            $"смысл — {totals[SearchSources.Meaning]} из {questions.Count}, вместе — {totals[SearchSources.All]} из {questions.Count}.");
        report.AppendLine("По языкам (вместе): " + string.Join(", ", byLanguage.Select(kv => $"{kv.Key} {kv.Value.Hits}/{kv.Value.Count}")));

        output.WriteLine(report.ToString());
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_SEARCH_REPORT") is { Length: > 0 } reportPath)
            await File.WriteAllTextAsync(reportPath, report.ToString());

        var rate = (double)totals[SearchSources.All] / questions.Count;
        Assert.True(rate >= MinimumTop5, $"Ожидаемая норма в первых пяти: {rate:P0} (нужно не меньше {MinimumTop5:P0}).");
    }

    [SearchQualityFact]
    public async Task Laws_outside_core_are_found_in_top_five()
    {
        var (db, search) = CreateSearch();
        await using var _ = db;
        var questions = LoadQuestions("outside-core-questions.json");
        var found = 0;
        foreach (var q in questions)
        {
            var result = await search.SearchAsync(q.Question_, PageLimit(), CancellationToken.None, SearchSources.All, SearchScope.AllLaws);
            var shown = result.Hits.Where(h => !h.BySynonym).Take(5).Concat(result.Hits.Where(h => h.BySynonym)).ToList();
            var keys = shown.Select(h => $"{h.LawSlug}/{h.Segment}").ToList();
            var index = keys.FindIndex(k => q.Expected.Contains(k));
            if (index >= 0) found++;
            output.WriteLine($"{q.Id}: {(index >= 0 ? $"{index + 1}-е" : "нет")} — {string.Join("; ", shown.Select(h => h.Citation.ToString()))}");
        }
        Assert.True((double)found / questions.Count >= MinimumOutsideCoreTop5,
            $"Законы вне ядра: нужная норма в первых пяти у {found} из {questions.Count}.");
    }

    /// <summary>
    /// Порог «подходящих норм» (S13, решение владельца 03.11.2026): все 20 тестовых вопросов владельца и короткие правовые
    /// запросы — с подходящими нормами; бессмыслица и вопросы не о праве — без них. Поиск — как на странице сайта
    /// (все законы, 20 результатов; переписывание вопроса не влияет: расстояние считается до исходного вопроса).
    /// </summary>
    [SearchQualityFact]
    public async Task Relevance_threshold_separates_legal_questions_from_unrelated()
    {
        var (db, search) = CreateSearch();
        await using var _ = db;
        var threshold = new SearchOptions().MaxRelevantDistance;
        var path = Path.Combine(AppContext.BaseDirectory, "Search", "relevance-questions.json");
        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(path));

        // Плюс 30 + 10 вопросов проверки поиска — тоже правовые
        var items = doc.RootElement.GetProperty("legal").EnumerateArray()
            .Select(e => (Id: e.GetProperty("id").GetString()!, Text: e.GetProperty("text").GetString()!, MustPass: true))
            .Concat(LoadQuestions().Concat(LoadQuestions("outside-core-questions.json")).Select(q => (Id: q.Id, Text: q.Question_, MustPass: true)))
            .Concat(doc.RootElement.GetProperty("unrelated").EnumerateArray()
                .Select(e => (Id: e.GetProperty("id").GetString()!, Text: e.GetProperty("text").GetString()!, MustPass: false)));

        var failures = new List<string>();
        foreach (var (id, text, mustPass) in items)
        {
            {
                var result = await search.SearchAsync(text, 20, CancellationToken.None, SearchSources.All, SearchScope.AllLaws);
                var relevant = result.HasRelevantHits(threshold);
                output.WriteLine(FormattableString.Invariant(
                    $"{id,-9} {(relevant ? "есть" : "нет "),-5} пять ближайших {result.MeaningCloseness:F3} ссылка {result.Hits.Any(h => h.ByCitation)} словарь {result.Terms.Count}"));
                if (relevant != mustPass) failures.Add(id);
            }
        }
        Assert.True(failures.Count == 0, $"Порог {threshold}: не так у {string.Join(", ", failures)}");
    }


    /// <summary>
    /// Поиск для консультации (S3a) находит только нормы законов ядра — и по словам, и по смыслу, и по заголовкам;
    /// нормы остальных законов не занимают места среди найденного. Исключение — нормы словаря синонимов
    /// (<see cref="SearchHit.BySynonym"/>): их консультация проверяет отдельно.
    /// </summary>
    [SearchQualityFact]
    public async Task Consultation_scope_finds_only_core_laws()
    {
        var (db, search) = CreateSearch();
        await using var _ = db;
        var core = (await db.Laws.Where(l => l.IsConsultationEnabled).Select(l => l.Slug).ToListAsync()).ToHashSet();
        Assert.NotEmpty(core);

        foreach (var q in LoadQuestions())
        {
            var result = await search.SearchAsync(q.Question_, 12, CancellationToken.None, SearchSources.All, SearchScope.ConsultationCore);
            Assert.NotEmpty(result.Hits);
            var outside = result.Hits.Where(h => !h.BySynonym && !core.Contains(h.LawSlug)).Select(h => h.Citation.ToString()).ToList();
            Assert.True(outside.Count == 0, $"{q.Id}: нормы вне ядра — {string.Join("; ", outside)}");
        }
    }
}
