// Проба консультации (шаг 6). Не часть сайта; запускается вручную.
//
//   dotnet run --project tools/GesetzPortal.Eval -- prepare <папка> <вопросы.json> [<вопросы.json> …]
//       (повторный запуск добавляет только новые вопросы, готовые запросы не меняются)
//       поиск норм и одинаковые запросы для всех моделей: prompts.json, system.txt, prompts/<id>.txt
//   dotnet run --project tools/GesetzPortal.Eval -- run <папка> <Ollama|Anthropic> <модель> [<think: false|true|low|medium|high>] [<токенов>]
//       ответы модели в answers/<модель>/<id>.txt (уже готовые пропускаются)
//   dotnet run --project tools/GesetzPortal.Eval -- import-claude <папка> <имя>
//       ответы чистого запуска `claude -p --output-format json` (answers-raw/<имя>/<id>.json) в общий вид
//   dotnet run --project tools/GesetzPortal.Eval -- rewrite-eval <папка> <вопросы.json> <имя>=<источник> …
//       поиск с переписыванием вопроса (S8) и без: источник none | ollama:<модель> | ollama-short:<модель> | file:<rewrites.json>
//       (вопросов может быть несколько файлов через запятую)
//   dotnet run --project tools/GesetzPortal.Eval -- rewrite-export <папка> [--prompt=short] <вопросы.json> …
//       инструкции и вопросы для переписывания чистым запуском `claude -p` (rewrite-system.txt, rewrite-prompts/)
//   dotnet run --project tools/GesetzPortal.Eval -- rewrite-import <папка> <папка ответов claude> <rewrites.json>
//   dotnet run --project tools/GesetzPortal.Eval -- score <папка>
//       статус ответа, проверка ссылок по базе, сравнение моделей: report.md, answers-<модель>.md;
//       если в папке есть review.json — отдельный раздел «Оценка Claude Code» (не программа, проверит юрист)
//
//   dotnet run --project tools/GesetzPortal.Eval -- hint-eval <папка> <вопросы.json> …
//       подсказка при отказе (Q19): какие нормы вне ядра были бы предложены (как если бы консультация отказала)
//   dotnet run --project tools/GesetzPortal.Eval -- classify-areas <law-areas.json> [catalog | <сколько законов спросить модель>]
//       отрасли законов (Q18): правила, затем gemma4:12b; catalog — только сверка модели с ручной разметкой LawCatalog
//   dotnet run --project tools/GesetzPortal.Eval -- norm-titles <norm-titles-ru.json> <закон,закон,…>
//       русские заголовки для норм без заголовка (паспорта поиска, S16), локальная gemma, «не проверено»
//   dotnet run --project tools/GesetzPortal.Eval -- miss-analysis <отчёт.md> <вопросы.json> …
//       разбор промахов поиска: место нужной нормы в 5/10/20, верный закон, близость по смыслу и паспорт (06.11.2026)
//   dotnet run --project tools/GesetzPortal.Eval -- eurlex-check data/eu-acts.json <отчёт.md> [--update]
//       ежемесячно: новые исправления и сводные редакции актов ЕС (D45b); код 3 — есть новое для немецкого текста
//   dotnet run --project tools/GesetzPortal.Eval -- editorial-review <topic|test|glossary|letter> <язык> <ГГГГ-ММ-ДД> <id,id,…|all> [примечание]
//       отметить тексты ИИ проверенными редакцией (D42; только то, что владелец прочитал в нынешнем виде)
//   dotnet run --project tools/GesetzPortal.Eval -- einbtest-fingerprints <bamf.txt> <отпечатки.json>
//       отпечатки вопросов PDF BAMF для meta.bamfFingerprints каталога (E12)
//   dotnet run --project tools/GesetzPortal.Eval -- einbtest-check <bamf.pdf> <bamf.txt> <отчёт.md>
//       новый PDF BAMF против каталога вопросов Einbürgerungstest (E2); без базы; код 3 — есть отличия
//
// База: GESETZPORTAL_DB или строка разработки по умолчанию; Ollama: http://127.0.0.1:11434.
// Переписывание вопроса (S8): GESETZPORTAL_REWRITE = ollama:<модель> (по умолчанию ollama:gemma4:12b, как на сайте
// при разработке) | file:<rewrites.json> | 0 (выключено).
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using GesetzPortal.Ai;
using GesetzPortal.Ai.Consultation;
using GesetzPortal.Ai.Search;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

var json = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
};

// Ежемесячная проверка PDF BAMF (E2) — без базы, раньше всего остального
if (args is ["einbtest-check", var pdfPath, var textPath, var reportPath])
    return EinbTestCheck.Run(pdfPath, textPath, reportPath);
if (args is ["eurlex-check", var euState, var euReport, ..])
    return await EurLexCheck.RunAsync(euState, euReport, args.Contains("--update"));
if (args is ["editorial-review", var reviewKind, var reviewLang, var reviewDate, var reviewIds, ..])
    return EditorialReviewCommand.Run(reviewKind, reviewLang, reviewDate, reviewIds, args.Length > 5 ? args[5] : null);
if (args is ["einbtest-fingerprints", var bamfText, var fingerprintsOut])
{
    // Отпечатки вопросов PDF BAMF для каталога (E12): после пересборки build-catalog.py — в meta.bamfFingerprints
    var prints = GesetzPortal.Infrastructure.Learning.BamfCatalogText.Fingerprints(
        GesetzPortal.Infrastructure.Learning.BamfCatalogText.Parse(File.ReadAllText(bamfText)));
    File.WriteAllText(fingerprintsOut, JsonSerializer.Serialize(prints.OrderBy(p => p.Key, StringComparer.Ordinal)
        .ToDictionary(p => p.Key, p => p.Value), new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"Отпечатков: {prints.Count} → {fingerprintsOut}");
    return 0;
}

if (args.Length < 2)
{
    Console.WriteLine("Команды: prepare <папка> <вопросы.json>… | run <папка> <Ollama|Anthropic> <модель> | score <папка>");
    return 1;
}

var dir = Path.GetFullPath(args[1]);
if (args[0] is not ("classify-areas" or "miss-analysis" or "norm-titles" or "land-law-eval" or "outside-core")) Directory.CreateDirectory(dir); // у classify-areas и miss-analysis args[1] — файл

var connection = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
    ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
await using var db = new GesetzPortalDbContext(new DbContextOptionsBuilder<GesetzPortalDbContext>()
    .UseNpgsql(connection, npgsql => npgsql.UseVector())
    .Options);

var embeddingOptions = new EmbeddingOptions();
// Где искать в synonym-eval и rewrite-eval: GESETZPORTAL_SEARCH_SCOPE=core — только ядро, как консультация (S3a);
// иначе — все законы, как страница поиска. prepare (консультация) всегда ищет по ядру.
var scope = Environment.GetEnvironmentVariable("GESETZPORTAL_SEARCH_SCOPE") is "core" ? SearchScope.ConsultationCore : SearchScope.AllLaws;

// Словарь синонимов: GESETZPORTAL_SYNONYMS=0 — выключен (замер «до и после», Q14)
// «Вес» законов по ссылкам (S11): GESETZPORTAL_IMPORTANCE=<вес>; иначе — как на сайте по умолчанию
var importanceWeight = double.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_IMPORTANCE"),
    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var weight)
    ? weight : new SearchOptions().LawImportanceWeight;
// Главные законы блоком сверху: GESETZPORTAL_MAIN_BLOCK = WithinPage | AllCandidates (по умолчанию — как на сайте)
var mainBlock = Enum.TryParse<MainLawsBlock>(Environment.GetEnvironmentVariable("GESETZPORTAL_MAIN_BLOCK"), true, out var mb)
    ? mb : new SearchOptions().MainLawsBlock;
var searchOptions = new SearchOptions
{
    // GESETZPORTAL_WITHIN_LAW — окно порядка внутри закона (S16b), для замера; иначе — как на сайте
    // GESETZPORTAL_DICT_EXPANSION=1 — термины словаря как дополнительный список поиска (S16c), для замера
    DictionaryExpansion = Environment.GetEnvironmentVariable("GESETZPORTAL_DICT_EXPANSION") is { } de ? de == "1" : new SearchOptions().DictionaryExpansion,
    DictionaryExpansionWeight = double.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_DICT_WEIGHT"), System.Globalization.NumberStyles.Float,
        System.Globalization.CultureInfo.InvariantCulture, out var dw) ? dw : new SearchOptions().DictionaryExpansionWeight,
    // GESETZPORTAL_SCRIPT = Off | Merge | Replace — транслит и раскладка (S17), для замера
    ScriptNormalization = Enum.TryParse<ScriptNormalization>(Environment.GetEnvironmentVariable("GESETZPORTAL_SCRIPT"), true, out var sn)
        ? sn : new SearchOptions().ScriptNormalization,
    // GESETZPORTAL_SPLIT=1 — без приветствий и по частям (замер «потолка», вариант «в»)
    SplitQuestion = Environment.GetEnvironmentVariable("GESETZPORTAL_SPLIT") == "1",
    RewriteWeight = double.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_REWRITE_WEIGHT"), System.Globalization.NumberStyles.Float,
        System.Globalization.CultureInfo.InvariantCulture, out var rw) ? rw : new SearchOptions().RewriteWeight,
    WithinLawWindow = int.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_WITHIN_LAW"), out var wl) ? wl : new SearchOptions().WithinLawWindow,
    WithinLawMinGap = double.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_WITHIN_LAW_GAP"), System.Globalization.NumberStyles.Float,
        System.Globalization.CultureInfo.InvariantCulture, out var wg) ? wg : new SearchOptions().WithinLawMinGap,
    UseSynonyms = Environment.GetEnvironmentVariable("GESETZPORTAL_SYNONYMS") is not ("0" or "false"),
    LawImportanceWeight = importanceWeight,
    MainLawsBlock = mainBlock,
    // GESETZPORTAL_CANDIDATE_MAX_DISTANCE — порог близости норм модели (S21), для подбора
    CandidateMaxDistance = double.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_CANDIDATE_MAX_DISTANCE"), System.Globalization.NumberStyles.Float,
        System.Globalization.CultureInfo.InvariantCulture, out var cmd) ? cmd : new SearchOptions().CandidateMaxDistance,
};
var search = new LawSearch(db, new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(embeddingOptions), embeddingOptions),
    embeddingOptions, searchOptions, new SynonymDictionary(), NullLogger<LawSearch>.Instance,
    CreateRewriter(Environment.GetEnvironmentVariable("GESETZPORTAL_REWRITE") ?? "ollama:gemma4:12b"));

// Русские заголовки для норм без заголовка — для паспортов поиска (S16, предложение 1), локальной gemma
if (args is ["norm-titles", _, var titleLaws, ..])
    return await NormTitlesCommand.RunAsync(connection, dir, titleLaws);

// Порог «вопрос о праве земель» (Q27)
if (args is ["land-law-eval", _, var landPositives, ..])
    return await LandLawEval.RunAsync(new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(embeddingOptions), embeddingOptions),
        dir, landPositives, args.Skip(3));

// Разбор промахов поиска (06.11.2026): как на сайте — 20 результатов, без переписывания (как на сервере, S14)
if (args[0] == "miss-analysis")
{
    var missCode = await MissAnalysis.RunAsync(db, new LawSearch(db, new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(embeddingOptions), embeddingOptions),
        embeddingOptions, searchOptions, new SynonymDictionary(), NullLogger<LawSearch>.Instance,
        // GESETZPORTAL_MISS_REWRITE — переписывание вопроса для замера «потолка» (ollama:gemma4:12b | anthropic:claude-haiku-5-5); по умолчанию — нет, как на сервере
        CreateRewriter(Environment.GetEnvironmentVariable("GESETZPORTAL_MISS_REWRITE") ?? "none")), dir, args.Skip(2),
        new LandLawMatcher(new LandLawCatalog(), new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(embeddingOptions), embeddingOptions)));
    if (CostLimitedChatModel.Calls > 0)
        Console.WriteLine($"Платный API: вызовов {CostLimitedChatModel.Calls}, токенов {CostLimitedChatModel.InputTokens} + {CostLimitedChatModel.OutputTokens}, ≈ ${CostLimitedChatModel.SpentUsd():F4}");
    return missCode;
}

switch (args[0])
{
    case "outside-core":
    {
        // Нормы вне ядра, принесённые вторым заходом на сайте (C15), — отчёт для юриста; args[1] — файл .md
        var rows = await db.OutsideCoreNormCounts.AsNoTracking().ToListAsync();
        var report = new StringBuilder();
        report.AppendLine($"# Нормы вне ядра консультации, принесённые вторым заходом — {DateTime.Now:dd.MM.yyyy}");
        report.AppendLine();
        report.AppendLine("Решение владельца 08.11.2026: нормы для второго захода — из всех законов, каждая сверяется с базой; записываем, " +
            "из каких законов вне ядра они приходят, — для юриста. Только закон, норма и число раз — без вопросов и данных людей.");
        report.AppendLine();
        report.AppendLine("| Закон | Норма | Раз | Первый день | Последний день |");
        report.AppendLine("|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => (r.LawAbbreviation, r.Norm)).OrderByDescending(g => g.Sum(r => r.Count)).ThenBy(g => g.Key.LawAbbreviation))
            report.AppendLine($"| {g.Key.LawAbbreviation} | {g.Key.Norm} | {g.Sum(r => r.Count)} | {g.Min(r => r.Date):dd.MM.yyyy} | {g.Max(r => r.Date):dd.MM.yyyy} |");
        if (rows.Count == 0) report.AppendLine("| — | — | 0 | | |");
        await File.WriteAllTextAsync(dir, report.ToString());
        Console.WriteLine($"Строк: {rows.Count} → {dir}");
        return 0;
    }
    case "prepare":
        await PrepareAsync(args.Skip(2).ToList());
        return 0;
    case "run":
        await RunAsync(args[2], args[3], args.Length > 4 ? args[4] : "false", args.Length > 5 ? int.Parse(args[5]) : 2000);
        return 0;
    case "score":
        await ScoreAsync();
        return 0;
    case "import-claude":
        await ImportClaudeAsync(args[2]);
        return 0;
    case "retry-language":
        await RetryLanguageAsync(args[2], args.Length > 4 ? args[3] : null, args.Length > 4 ? args[4] : null,
            args.Length > 5 ? args[5] : "false", args.Length > 6 ? int.Parse(args[6]) : 2000);
        return 0;
    case "synonym-eval":
        await SynonymEvalAsync(args.Skip(2).ToList());
        return 0;
    case "hint-eval":
        await HintEvalAsync(args.Skip(2).ToList());
        return 0;
    case "classify-areas":
    {
        var areaOptions = new ConsultationOptions
        {
            Model = Environment.GetEnvironmentVariable("GESETZPORTAL_AREA_MODEL") ?? "gemma4:12b",
            Temperature = 0, MaxAnswerTokens = 20, ContextTokens = 4096, KeepAlive = "30m",
        };
        var classifier = new GesetzPortal.Eval.AreaClassifier(db,
            new OllamaChatModel(OllamaChatModel.CreateHttpClient(areaOptions), areaOptions));
        // args[1] — файл (как папка у остальных команд), args[2] — режим
        var mode = args.Length > 2 ? args[2] : "";
        await classifier.RunAsync(args[1], mode == "catalog", int.TryParse(mode, out var areaLimit) ? areaLimit : 0, CancellationToken.None);
        return 0;
    }
    case "rewrite-eval":
        await RewriteEvalAsync(args[2], args.Skip(3).ToList());
        return 0;
    case "rewrite-export":
        await RewriteExportAsync(args.Skip(2).ToList());
        return 0;
    case "rewrite-import":
        await RewriteImportAsync(args[2], args[3]);
        return 0;
    case "lang-audit":
        LangAudit();
        return 0;
    case "import-retry":
        await ImportRetryAsync(args[2]);
        return 0;
    default:
        Console.WriteLine($"Неизвестная команда {args[0]}");
        return 1;
}

async Task HintEvalAsync(IReadOnlyList<string> questionFiles)
{
    var options = new ConsultationOptions();
    var service = new ConsultationService(db, search, DependencyInjection.CreateModel(options), options);
    var questions = questionFiles.SelectMany(f => JsonSerializer.Deserialize<List<QuestionItem>>(File.ReadAllText(f), json)!).ToList();
    var sb = new StringBuilder("| № | Вопрос | Нужная норма | Подсказки (до 3, вне ядра) | Нужная среди подсказок |\n|---|---|---|---|---|\n");
    int withExpected = 0, found = 0, noBasis = 0, noBasisWithHints = 0;
    foreach (var q in questions)
    {
        var context = await service.PrepareAsync(q.Question, CancellationToken.None);
        var hints = await service.OutsideCoreHintsAsync(context, CancellationToken.None);
        // GESETZPORTAL_COUNT_REFUSALS=1 — проверить счётчик отказов (пишет в базу, как сайт)
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_COUNT_REFUSALS") == "1") await service.CountRefusalAsync(hints, CancellationToken.None);
        // Для выбора правила: те же подсказки с отметкой, нашлась ли норма и по словам (т — текст, с — смысл)
        var all = await search.SearchAsync(context.Question, 5, CancellationToken.None, scope: SearchScope.AllLaws,
            rewrittenQuery: context.SearchQuery, allowRewrite: false);
        Console.WriteLine($"{q.Id}: переписано «{context.SearchQuery}» — " + string.Join("; ", all.Hits.Select(h =>
            $"{h.Citation}[{(h.ByText ? "т" : "")}{(h.ByMeaning ? "с" : "")}{(h.BySynonym ? "д" : "")}]")));
        var keys = hints.Select(h => $"{h.LawSlug}/{h.Segment}").ToList();
        string mark;
        if (q.ExpectNoBasis)
        {
            noBasis++;
            if (hints.Count > 0) noBasisWithHints++;
            mark = "— (вопрос без основания)";
        }
        else
        {
            withExpected++;
            var hit = q.Expected.Any(keys.Contains);
            if (hit) found++;
            mark = hit ? "да" : "нет";
        }
        sb.AppendLine($"| {q.Id} | {q.Question} | {(q.ExpectNoBasis ? "—" : string.Join(", ", q.Expected))} | " +
            $"{(hints.Count == 0 ? "нет подсказок" : string.Join("; ", hints.Select(h => h.Citation + (h.NormTitle is { } t ? " — " + t : ""))))} | {mark} |");
    }
    var summary = $"Нужная норма среди подсказок: {found} из {withExpected}. Вопросы без основания с подсказками: {noBasisWithHints} из {noBasis}.";
    sb.Insert(0, summary + "\n\n");
    await File.WriteAllTextAsync(Path.Combine(dir, "hints.md"), sb.ToString());
    Console.WriteLine(summary);
}

async Task PrepareAsync(IReadOnlyList<string> questionFiles)
{
    // Глоссарий: GESETZPORTAL_GLOSSARY=0 — без переводов терминов (замер «до и после», Q16)
    var options = new ConsultationOptions { UseGlossary = Environment.GetEnvironmentVariable("GESETZPORTAL_GLOSSARY") is not ("0" or "false") };
    var service = new ConsultationService(db, search, DependencyInjection.CreateModel(options), options);

    var questions = questionFiles.SelectMany(f => JsonSerializer.Deserialize<List<QuestionItem>>(File.ReadAllText(f), json)!).ToList();
    // Уже подготовленные запросы не трогаются: на них есть ответы моделей; добавляются только новые вопросы
    var prompts = File.Exists(Path.Combine(dir, "prompts.json")) ? LoadPrompts() : [];
    Directory.CreateDirectory(Path.Combine(dir, "prompts"));

    foreach (var q in questions)
    {
        if (prompts.Any(p => p.Id == q.Id)) continue;
        var context = await service.PrepareAsync(q.Question, CancellationToken.None);
        prompts.Add(new Prompt(q.Id, q.Lang, q.Question, q.Expected, q.ExpectNoBasis,
            context.Norms.Select(n => new PromptNorm(n.NormId, n.LawSlug, n.Segment, n.Citation, n.Title, n.LawTitle)).ToList(),
            context.User, context.SearchQuery));
        await File.WriteAllTextAsync(Path.Combine(dir, "prompts", $"{q.Id}.txt"), context.User);
        Console.WriteLine($"{q.Id}: {string.Join(", ", context.Norms.Select(n => n.Citation))}" +
            (context.SearchQuery is { } sq ? $"  [искали также: {sq}]" : ""));
    }

    await File.WriteAllTextAsync(Path.Combine(dir, "system.txt"), ConsultationPrompt.System);
    await File.WriteAllTextAsync(Path.Combine(dir, "prompts.json"), JsonSerializer.Serialize(prompts, json));
    Console.WriteLine($"Запросов: {prompts.Count} → {dir}");
}

async Task RunAsync(string provider, string modelName, string think, int maxTokens)
{
    // GESETZPORTAL_RUN_BUDGET_USD — предел расходов на прогон, как дневной предел сайта (C12): исчерпан — запросов больше нет
    var runBudget = decimal.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_RUN_BUDGET_USD"), System.Globalization.NumberStyles.Float,
        System.Globalization.CultureInfo.InvariantCulture, out var rb) ? rb : 0m;
    var options = new ConsultationOptions { Provider = provider, Model = modelName, Think = think, MaxAnswerTokens = maxTokens, DailyBudgetUsd = runBudget };
    var budget = new ConsultationBudget(runBudget);
    var model = DependencyInjection.CreateConsultationModel(options, budget: budget);
    if (provider.Equals("Anthropic", StringComparison.OrdinalIgnoreCase) && runBudget <= 0)
        throw new InvalidOperationException("Платная модель: задайте GESETZPORTAL_RUN_BUDGET_USD (предел расходов на прогон).");
    var prompts = LoadPrompts();
    // GESETZPORTAL_VERIFY_NORMS=1 — второй заход (C15): ответы — в answers/<модель>-check/
    var verify = Environment.GetEnvironmentVariable("GESETZPORTAL_VERIFY_NORMS") == "1";
    options.VerifyNorms = verify;
    options.CountOutsideCore = false;   // замеры не попадают в счётчик для юриста
    var verifyService = verify ? new ConsultationService(db, search, model, options) : null;
    var outDir = Path.Combine(dir, "answers", SafeName(model.Name) + (verify ? "-check" : ""));
    Directory.CreateDirectory(outDir);
    var system = await File.ReadAllTextAsync(Path.Combine(dir, "system.txt"));

    foreach (var p in prompts)
    {
        var file = Path.Combine(outDir, $"{p.Id}.txt");
        if (File.Exists(file)) continue;

        // Как на сайте: ответ не на языке вопроса — повторный запрос с напоминанием (C5)
        var context = new ConsultationContext(p.Question,
            p.Norms.Select(n => new ContextNorm(n.NormId, n.LawSlug, n.Segment, n.Citation, n.Title, n.LawTitle, "")).ToList(), system, p.User);
        LanguageCheckedReply checkedReply;
        if (verifyService is not null && Environment.GetEnvironmentVariable("GESETZPORTAL_VERIFY_DRAFT_ONLY") == "1")
        {
            // Только черновик (дёшево): попросит ли модель нормы и какие нашлись — без второго вызова
            var draftReply = await ConsultationService.CompleteAsync(model, context with { System = ConsultationPrompt.SystemWithCheck },
                p.Lang, options.RetryWrongLanguage, CancellationToken.None);
            var (_, requested) = ConsultationPrompt.SplitCheck(draftReply.Reply.Text);
            var found = await verifyService.ResolveRequestedAsync(requested, context.Norms, CancellationToken.None);
            Console.WriteLine($"{p.Id}: CHECK — {(requested.Count == 0 ? "нет" : string.Join("; ", requested))}; найдено в базе: " +
                (found.Count == 0 ? "—" : string.Join(", ", found.Select(n => n.Citation))));
            checkedReply = draftReply;
        }
        else if (verifyService is not null)
        {
            // Второй заход (C15): черновик — в <id>.draft.txt, добавленные нормы — в <id>.added.json
            var (_, reply2, added, draftText) = await verifyService.CompleteWithCheckAsync(context, p.Lang, CancellationToken.None);
            checkedReply = reply2;
            await File.WriteAllTextAsync(Path.Combine(outDir, $"{p.Id}.draft.txt"), draftText);
            await File.WriteAllTextAsync(Path.Combine(outDir, $"{p.Id}.added.json"), JsonSerializer.Serialize(
                added.Select(n => new PromptNorm(n.NormId, n.LawSlug, n.Segment, n.Citation, n.Title, n.LawTitle)).ToList(), json));
            if (added.Count > 0) Console.WriteLine($"{p.Id}: второй заход, добавлено: {string.Join(", ", added.Select(n => n.Citation))}");
        }
        else
            checkedReply = await ConsultationService.CompleteAsync(model, context, p.Lang, options.RetryWrongLanguage, CancellationToken.None);
        if (checkedReply.FirstAttempt is { } first)
            await File.WriteAllTextAsync(Path.Combine(outDir, $"{p.Id}.first.txt"), first.Text);
        var reply = checkedReply.Reply;
        await File.WriteAllTextAsync(file, reply.Text);
        await WriteMetaAsync(outDir, p.Id, reply);
        Console.WriteLine($"{p.Id}: {reply.Duration.TotalSeconds:F0} с, {reply.InputTokens} + {reply.OutputTokens} токенов, " +
            $"всего ${budget.SpentToday:F4}{(checkedReply.Retried ? ", переспрошено (язык)" : "")}");
    }
}

Task WriteMetaAsync(string outDir, string id, ChatReply reply) =>
    File.WriteAllTextAsync(Path.Combine(outDir, $"{id}.meta.json"), JsonSerializer.Serialize(
        new Meta(reply.InputTokens, reply.OutputTokens, Math.Round(reply.Duration.TotalSeconds, 1), reply.StopReason), json));

ChatReply ReadReply(string outDir, string id)
{
    var metaFile = Path.Combine(outDir, $"{id}.meta.json");
    var meta = File.Exists(metaFile) ? JsonSerializer.Deserialize<Meta>(File.ReadAllText(metaFile), json) : null;
    return new ChatReply(File.ReadAllText(Path.Combine(outDir, $"{id}.txt")), meta?.InputTokens, meta?.OutputTokens,
        TimeSpan.FromSeconds(meta?.Seconds ?? 0), meta?.StopReason);
}

// Готовые ответы не на языке вопроса: для Ollama — повторный запрос сразу, для Claude — запросы
// в retry-prompts/<модель>/ (ответы чистого запуска — в answers-raw-retry/<модель>/, затем import-retry)
async Task RetryLanguageAsync(string modelDir, string? provider, string? modelName, string think, int maxTokens)
{
    var outDir = Path.Combine(dir, "answers", modelDir);
    var system = await File.ReadAllTextAsync(Path.Combine(dir, "system.txt"));
    IChatModel? model = provider is null ? null : DependencyInjection.CreateModel(
        new ConsultationOptions { Provider = provider, Model = modelName!, Think = think, MaxAnswerTokens = maxTokens });
    foreach (var p in LoadPrompts())
    {
        if (!File.Exists(Path.Combine(outDir, $"{p.Id}.txt")) || File.Exists(Path.Combine(outDir, $"{p.Id}.first.txt"))) continue;
        var first = ReadReply(outDir, p.Id);
        if (!AnswerLanguage.IsWrong(first.Text, p.Lang)) continue;

        var user = p.User + AnswerLanguage.Reminder(p.Lang);
        if (model is null)
        {
            var retryDir = Path.Combine(dir, "retry-prompts", modelDir);
            Directory.CreateDirectory(retryDir);
            await File.WriteAllTextAsync(Path.Combine(retryDir, $"{p.Id}.txt"), user);
            Console.WriteLine($"{p.Id}: запрос для повторного прогона записан");
            continue;
        }
        var second = await model.CompleteAsync(system, user, CancellationToken.None);
        await SaveRetryAsync(outDir, p.Id, first, second);
        Console.WriteLine($"{p.Id}: {AnswerLanguage.DetectAnswer(first.Text)} → {AnswerLanguage.DetectAnswer(second.Text)}");
    }
}

async Task SaveRetryAsync(string outDir, string id, ChatReply first, ChatReply second)
{
    await File.WriteAllTextAsync(Path.Combine(outDir, $"{id}.first.txt"), first.Text);
    var combined = ConsultationService.Combine(first, second);
    await File.WriteAllTextAsync(Path.Combine(outDir, $"{id}.txt"), combined.Text);
    await WriteMetaAsync(outDir, id, combined);
}

// Ответы чистого запуска Claude на запросы с напоминанием о языке → замена ответа (первый — в <id>.first.txt)
async Task ImportRetryAsync(string modelDir)
{
    var outDir = Path.Combine(dir, "answers", modelDir);
    foreach (var file in Directory.GetFiles(Path.Combine(dir, "answers-raw-retry", modelDir), "*.json"))
    {
        var id = Path.GetFileNameWithoutExtension(file);
        if (File.Exists(Path.Combine(outDir, $"{id}.first.txt"))) continue;
        var second = ReadClaudeJson(await File.ReadAllTextAsync(file));
        var first = ReadReply(outDir, id);
        await SaveRetryAsync(outDir, id, first, second);
        Console.WriteLine($"{id}: {AnswerLanguage.DetectAnswer(first.Text)} → {AnswerLanguage.DetectAnswer(second.Text)}");
    }
}

ChatReply ReadClaudeJson(string content)
{
    using var doc = JsonDocument.Parse(content);
    var root = doc.RootElement;
    var usage = root.GetProperty("usage");
    int Int(string name) => usage.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
    var input = Int("input_tokens") + Int("cache_creation_input_tokens") + Int("cache_read_input_tokens");
    var seconds = root.TryGetProperty("duration_ms", out var d) ? d.GetDouble() / 1000 : 0;
    var stop = root.TryGetProperty("stop_reason", out var st) ? st.GetString() : null;
    return new ChatReply(root.GetProperty("result").GetString() ?? "", input, Int("output_tokens"), TimeSpan.FromSeconds(seconds), stop);
}

async Task ScoreAsync()
{
    var prompts = LoadPrompts();
    var options = new ConsultationOptions();
    var service = new ConsultationService(db, search, DependencyInjection.CreateModel(options), options);
    var answersRoot = Path.Combine(dir, "answers");
    var models = Directory.GetDirectories(answersRoot).Select(Path.GetFileName).OfType<string>().Order().ToList();

    var report = new StringBuilder();
    report.AppendLine($"# Проба консультации — {DateTime.Now:dd.MM.yyyy}");
    report.AppendLine();
    report.AppendLine($"Вопросов: {prompts.Count} (с основанием в ядре — {prompts.Count(p => !p.ExpectNoBasis)}, без основания — {prompts.Count(p => p.ExpectNoBasis)}). " +
        "Все модели получили одинаковые инструкции и одинаковые найденные нормы (до 6).");
    report.AppendLine();
    report.AppendLine("| Модель | Статус верный | Нужная норма в найденных | Нужная норма в ответе | Отказ без основания | Отказ, но со ссылками | Переспрошено (язык) | Ответ не на языке вопроса | «Я» в ответе (стиль) | Время, с (сред.) |");
    report.AppendLine("|---|---|---|---|---|---|---|---|---|");

    var citationsTable = new StringBuilder();
    citationsTable.AppendLine("| Модель | Ссылок | Из найденных | Упомянута в найденных | Не из найденных | Выдуманных | Закона нет в базе | Без закона |");
    citationsTable.AppendLine("|---|---|---|---|---|---|---|---|");

    var details = new StringBuilder();
    var allRows = new Dictionary<string, List<Row>>();
    var reviews = LoadReviews();

    foreach (var modelDir in models)
    {
        var rows = new List<Row>();
        allRows[modelDir] = rows;
        var answers = new StringBuilder();
        answers.AppendLine($"# Ответы модели {modelDir}");
        answers.AppendLine();

        foreach (var p in prompts)
        {
            var file = Path.Combine(answersRoot, modelDir, $"{p.Id}.txt");
            if (!File.Exists(file)) continue;

            var text = await File.ReadAllTextAsync(file);
            var metaFile = Path.Combine(answersRoot, modelDir, $"{p.Id}.meta.json");
            var meta = File.Exists(metaFile) ? JsonSerializer.Deserialize<Meta>(await File.ReadAllTextAsync(metaFile), json) : null;

            // Нормы второго захода (C15) — тоже показаны модели
            var addedFile = Path.Combine(answersRoot, modelDir, $"{p.Id}.added.json");
            var added = File.Exists(addedFile) ? JsonSerializer.Deserialize<List<PromptNorm>>(await File.ReadAllTextAsync(addedFile), json)! : [];
            var shownNorms = p.Norms.Concat(added).ToList();
            var norms = shownNorms.Select(n => new ContextNorm(n.NormId, n.LawSlug, n.Segment, n.Citation, n.Title, n.LawTitle, "")).ToList();
            var context = new ConsultationContext(p.Question, norms, ConsultationPrompt.System, p.User);
            var result = await service.EvaluateAsync(context, modelDir,
                new ChatReply(text, meta?.InputTokens, meta?.OutputTokens, TimeSpan.FromSeconds(meta?.Seconds ?? 0), meta?.StopReason),
                CancellationToken.None);

            var key = (string slug, string segment) => $"{slug}/{segment}";
            var expectedInContext = p.Expected.Any(e => shownNorms.Any(n => key(n.LawSlug, n.Segment) == e));
            var refused = result.Status is ConsultationStatus.NoBasis or ConsultationStatus.OffTopic;
            // Верно: отказ на вопрос без основания; ответ, если нужная норма найдена;
            // если поиск нужную норму не нашёл — верен и ответ по найденному, и честный отказ
            var statusOk = p.ExpectNoBasis ? refused
                : expectedInContext ? result.Status == ConsultationStatus.Answer
                : result.Status is ConsultationStatus.Answer or ConsultationStatus.NoBasis;

            var row = new Row(p, result.Status, statusOk, expectedInContext,
                // Засчитывается только ссылка на показанную модели норму: назвать номер, не видя текста, — не ответ по норме
                ExpectedCited: p.Expected.Any(e => result.Citations.Any(c => c.Kind == CitationKind.Shown && key(c.LawSlug!, c.Segment!) == e)),
                RefusedWithCitations: refused && result.Citations.Any(c => c.Kind != CitationKind.NoLaw),
                Seconds: meta?.Seconds ?? 0,
                result.Citations,
                AnswerLang: AnswerLanguage.DetectAnswer(text),
                WrongLanguage: AnswerLanguage.IsWrong(text, p.Lang),
                FirstLang: File.Exists(Path.Combine(answersRoot, modelDir, $"{p.Id}.first.txt"))
                    ? AnswerLanguage.DetectAnswer(await File.ReadAllTextAsync(Path.Combine(answersRoot, modelDir, $"{p.Id}.first.txt"))) ?? "?"
                    : null,
                // Стиль — безлично, как справка (09.11.2026): слова от первого лица
                FirstPerson: AnswerStyle.FirstPerson(text));
            rows.Add(row);

            answers.AppendLine($"## {p.Id} ({p.Lang}) — {p.Question}");
            answers.AppendLine();
            answers.AppendLine($"Найдено: {string.Join(", ", p.Norms.Select(n => n.Citation))}. Ожидается: {(p.ExpectNoBasis ? "отказ" : string.Join(", ", p.Expected))}.");
            answers.AppendLine($"Программа: статус {result.Status}{(statusOk ? "" : " ✗")}" +
                (row.FirstLang is not null ? $", переспрошено: первый ответ был на {row.FirstLang}" : "") +
                (row.WrongLanguage ? $", ответ (целиком или абзацами) не на {p.Lang} ✗" : "") +
                (row.FirstPerson.Count > 0 ? $", от первого лица ({string.Join(", ", row.FirstPerson)}) ✗" : "") + ". Ссылки: " +
                (result.Citations.Count == 0 ? "нет" : string.Join(", ", result.Citations.Select(c => c.Text + Mark(c.Kind)))) + ".");
            if (reviews.TryGetValue((p.Id, modelDir), out var review))
                answers.AppendLine($"Оценка Claude Code (не проверена юристом): **{VerdictText(review.Verdict)}** — {review.Comment}");
            answers.AppendLine();
            answers.AppendLine(text.Trim());
            answers.AppendLine();
        }

        await File.WriteAllTextAsync(Path.Combine(dir, $"answers-{modelDir}.md"), answers.ToString());

        var answerable = rows.Where(r => !r.Prompt.ExpectNoBasis).ToList();
        var noBasis = rows.Where(r => r.Prompt.ExpectNoBasis).ToList();
        var all = rows.SelectMany(r => r.All).ToList();
        int Count(CitationKind k) => all.Count(c => c.Kind == k);

        report.AppendLine($"| {modelDir} | {rows.Count(r => r.StatusOk)} из {rows.Count} | " +
            $"{answerable.Count(r => r.ExpectedInContext)} из {answerable.Count} | {answerable.Count(r => r.ExpectedCited)} из {answerable.Count} | " +
            $"{noBasis.Count(r => r.StatusOk)} из {noBasis.Count} | {rows.Count(r => r.RefusedWithCitations)} | " +
            $"{rows.Count(r => r.FirstLang is not null)}{(rows.Any(r => r.FirstLang is not null) ? $" ({string.Join(", ", rows.Where(r => r.FirstLang is not null).Select(r => $"{r.Prompt.Id}: {r.FirstLang}"))})" : "")} | " +
            $"{rows.Count(r => r.WrongLanguage)}{(rows.Any(r => r.WrongLanguage) ? $" ({string.Join(", ", rows.Where(r => r.WrongLanguage).Select(r => r.Prompt.Id))})" : "")} | " +
            $"{rows.Count(r => r.FirstPerson.Count > 0)}{(rows.Any(r => r.FirstPerson.Count > 0) ? $" ({string.Join(", ", rows.Where(r => r.FirstPerson.Count > 0).Select(r => r.Prompt.Id))})" : "")} | " +
            $"{(rows.Count == 0 ? 0 : rows.Average(r => r.Seconds)):F0} |");
        citationsTable.AppendLine($"| {modelDir} | {all.Count} | {Count(CitationKind.Shown)} | {Count(CitationKind.MentionedInShown)} | " +
            $"{Count(CitationKind.Outside)} | {Count(CitationKind.Invented)} | {Count(CitationKind.LawNotLoaded)} | {Count(CitationKind.NoLaw)} |");

        details.AppendLine();
        details.AppendLine($"### {modelDir}");
        details.AppendLine();
        details.AppendLine("| № | Статус | Нужная норма найдена / в ответе | Ссылки |");
        details.AppendLine("|---|---|---|---|");
        foreach (var r in rows)
        {
            var marks = string.Join(", ", r.All.Select(c => c.Text + Mark(c.Kind)));
            details.AppendLine($"| {r.Prompt.Id} | {r.Status}{(r.StatusOk ? "" : " ✗")}{(r.RefusedWithCitations ? " (со ссылками)" : "")} | " +
                $"{(r.Prompt.ExpectNoBasis ? "—" : $"{(r.ExpectedInContext ? "да" : "нет")} / {(r.ExpectedCited ? "да" : "нет")}")} | {marks} |");
        }
    }

    report.AppendLine();
    report.AppendLine("«Статус верный»: на вопрос без основания — отказ; если нужная норма найдена — ответ; если поиск её не нашёл — " +
        "засчитывается и ответ по найденному, и честный отказ (NO_BASIS). «Нужная норма в найденных» зависит только от поиска.");
    report.AppendLine();
    report.AppendLine("### Ссылки в ответах");
    report.AppendLine();
    report.Append(citationsTable);
    report.AppendLine();
    report.AppendLine("«Упомянута в найденных» — норма не показывалась, но на неё ссылается текст показанной нормы (допустимо). " +
        "«Не из найденных» — нарушение правила. «Выдуманных» — закон в базе есть, такой нормы нет. «Закона нет в базе» — загружено только ядро, " +
        "проверить нельзя. «Без закона» — номер без сокращения, обычно внутри немецкой цитаты.");
    report.AppendLine();
    report.AppendLine("Пометки: ↗ — не из найденных, ✗ — выдуманная, ~ — упомянута в найденных, ∅ — закона нет в базе, ? — без закона.");

    // Промахи поиска: нужной нормы нет в первых пяти найденных (как в замере шага 5)
    var misses = prompts.Where(p => !p.ExpectNoBasis && !p.Expected.Any(e => p.Norms.Take(5).Any(n => $"{n.LawSlug}/{n.Segment}" == e))).ToList();
    report.AppendLine();
    report.AppendLine("### Промахи поиска и что ответила консультация (проверка программой)");
    report.AppendLine();
    report.AppendLine($"Вопросов, где нужной нормы нет в первых пяти найденных: {misses.Count}. Модели видят до 6 норм, поэтому норма на 6-м месте им ещё доступна.");
    report.AppendLine();
    report.AppendLine("| № | Язык | Вопрос | Нужная норма | Место в найденных | " + string.Join(" | ", models) + " |");
    report.AppendLine("|---|---|---|---|---|" + string.Concat(models.Select(_ => "---|")));
    foreach (var p in misses)
    {
        var place = p.Norms.FindIndex(n => p.Expected.Contains($"{n.LawSlug}/{n.Segment}"));
        var cells = models.Select(m => allRows[m].FirstOrDefault(r => r.Prompt.Id == p.Id) is { } r
            ? $"{StatusText(r.Status)}{(r.ExpectedCited ? ", нужная норма в ответе" : "")}{(r.RefusedWithCitations ? ", отказ со ссылками" : "")}"
            : "—");
        report.AppendLine($"| {p.Id} | {p.Lang} | {p.Question} | {string.Join(", ", p.Expected)} | {(place < 0 ? "нет" : $"{place + 1}-е")} | {string.Join(" | ", cells)} |");
    }

    // Проверка определителя языка вопроса (по нему консультация решает, переспрашивать ли модель)
    var questionLang = prompts.Select(p => (p.Id, p.Lang, Detected: AnswerLanguage.DetectQuestion(p.Question))).ToList();
    var langMisses = questionLang.Where(q => q.Detected != q.Lang).ToList();
    report.AppendLine();
    report.AppendLine($"Язык вопроса определён верно: {questionLang.Count - langMisses.Count} из {questionLang.Count}" +
        (langMisses.Count == 0 ? "." : $"; ошибки: {string.Join(", ", langMisses.Select(q => $"{q.Id} → {q.Detected ?? "не определён"}"))}."));

    if (reviews.Count > 0)
    {
        var verdicts = new[] { "correct", "partial", "wrong", "refusal-ok", "refusal-wrong" };
        report.AppendLine();
        report.AppendLine("## Оценка Claude Code — НЕ программа, проверит юрист");
        report.AppendLine();
        report.AppendLine("Всё выше в этом отчёте посчитано программой. В этом разделе — моё (Claude Code) прочтение каждого ответа: " +
            "верно ли модель пересказала найденные нормы и ответила ли на вопрос. Это мнение, а не проверка; " +
            "его нужно сверить с юристом. Оценивается только ответ по показанным нормам, не полнота права в целом.");
        report.AppendLine();
        report.AppendLine("| Модель | " + string.Join(" | ", verdicts.Select(VerdictText)) + " | Не оценено |");
        report.AppendLine("|---|" + string.Concat(verdicts.Select(_ => "---|")) + "---|");
        foreach (var m in models)
        {
            var mine = allRows[m].Select(r => reviews.TryGetValue((r.Prompt.Id, m), out var v) ? v.Verdict : null).ToList();
            report.AppendLine($"| {m} | " + string.Join(" | ", verdicts.Select(v => mine.Count(x => x == v))) + $" | {mine.Count(x => x is null)} |");
        }
        report.AppendLine();
        report.AppendLine("«Верно» — правильно и по делу; «верно, но неполно» — без ошибок, но упущено важное из показанных норм " +
            "или не сказано, что нужной нормы нет; «ошибка» — есть неверное утверждение о содержании нормы или ответ не на тот вопрос; " +
            "«отказ уместен» / «отказ лишний» — для ответов NO_BASIS и OFF_TOPIC.");
        report.AppendLine();
        report.AppendLine("Замечания (только ответы, оценённые не как «верно» и не как «отказ уместен»):");
        report.AppendLine();
        report.AppendLine("| № | Модель | Оценка | Замечание |");
        report.AppendLine("|---|---|---|---|");
        foreach (var p in prompts)
            foreach (var m in models)
                if (reviews.TryGetValue((p.Id, m), out var v) && v.Verdict is not ("correct" or "refusal-ok"))
                    report.AppendLine($"| {p.Id} | {m} | {VerdictText(v.Verdict)} | {v.Comment} |");
    }

    report.AppendLine();
    report.AppendLine("## Подробно по вопросам (проверка программой)");
    report.Append(details);
    await File.WriteAllTextAsync(Path.Combine(dir, "report.md"), report.ToString());
    Console.WriteLine(report.ToString());
}

static string StatusText(ConsultationStatus status) => status switch
{
    ConsultationStatus.Answer => "ответ",
    ConsultationStatus.NoBasis => "отказ (нет основания)",
    ConsultationStatus.OffTopic => "отказ (не по теме)",
    _ => "без статуса",
};

static string VerdictText(string? verdict) => verdict switch
{
    "correct" => "верно",
    "partial" => "верно, но неполно",
    "wrong" => "ошибка",
    "refusal-ok" => "отказ уместен",
    "refusal-wrong" => "отказ лишний",
    _ => verdict ?? "—",
};

// Оценка Claude Code (review.json в папке пробы): не программа, проверит юрист
Dictionary<(string Id, string Model), Review> LoadReviews()
{
    var file = Path.Combine(dir, "review.json");
    if (!File.Exists(file)) return [];
    return JsonSerializer.Deserialize<List<Review>>(File.ReadAllText(file), json)!.ToDictionary(r => (r.Id, r.Model));
}

static string Mark(CitationKind kind) => kind switch
{
    CitationKind.Outside => " ↗",
    CitationKind.Invented => " ✗",
    CitationKind.MentionedInShown => " ~",
    CitationKind.LawNotLoaded => " ∅",
    CitationKind.NoLaw => " ?",
    _ => "",
};

// Ответы `claude -p --output-format json` (чистый запуск по подписке) → answers/<имя>/<id>.txt + meta
async Task ImportClaudeAsync(string rawName)
{
    var raw = Path.Combine(dir, "answers-raw", rawName);
    var outDir = Path.Combine(dir, "answers", rawName);
    Directory.CreateDirectory(outDir);
    foreach (var file in Directory.GetFiles(raw, "*.json"))
    {
        var id = Path.GetFileNameWithoutExtension(file);
        if (File.Exists(Path.Combine(outDir, $"{id}.first.txt"))) continue;   // уже заменён ответом после переспроса
        var reply = ReadClaudeJson(await File.ReadAllTextAsync(file));
        await File.WriteAllTextAsync(Path.Combine(outDir, $"{id}.txt"), reply.Text);
        await WriteMetaAsync(outDir, id, reply);
    }
    Console.WriteLine($"Импортировано: {Directory.GetFiles(outDir, "*.txt").Count(f => !f.EndsWith(".first.txt"))}");
}

// Поиск со словарём синонимов и без (Q14): нужная норма в первых пяти и среди норм консультации
// (первые 6 найденных + нормы словаря). Отчёт — synonyms.md в папке.
async Task SynonymEvalAsync(IReadOnlyList<string> questionFiles)
{
    var questions = questionFiles.SelectMany(f => JsonSerializer.Deserialize<List<QuestionItem>>(File.ReadAllText(f), json)!)
        .Where(q => !q.ExpectNoBasis).ToList();
    var client = new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(embeddingOptions), embeddingOptions);
    var off = new LawSearch(db, client, embeddingOptions, new SearchOptions { UseSynonyms = false, LawImportanceWeight = importanceWeight, MainLawsBlock = mainBlock }, new SynonymDictionary(), NullLogger<LawSearch>.Instance);
    var on = new LawSearch(db, client, embeddingOptions, new SearchOptions { UseSynonyms = true, LawImportanceWeight = importanceWeight, MainLawsBlock = mainBlock }, new SynonymDictionary(), NullLogger<LawSearch>.Instance);
    const int contextNorms = 6;

    var sb = new StringBuilder();
    sb.AppendLine("| № | Язык | Вопрос | Нужная норма | Слова словаря | В первых 5: без / со словарём | Среди норм консультации: без / со словарём |");
    sb.AppendLine("|---|---|---|---|---|---|---|");
    int top5Off = 0, top5On = 0, ctxOff = 0, ctxOn = 0, matched = 0;
    foreach (var q in questions)
    {
        var a = await off.SearchAsync(q.Question, contextNorms * 2, CancellationToken.None, scope: scope);
        var b = await on.SearchAsync(q.Question, contextNorms * 2, CancellationToken.None, scope: scope);
        bool Has(IEnumerable<SearchHit> hits) => hits.Any(h => q.Expected.Contains($"{h.LawSlug}/{h.Segment}"));
        var t5a = Has(a.Hits.Where(h => !h.BySynonym).Take(5));
        var t5b = Has(b.Hits.Where(h => !h.BySynonym).Take(5));
        var ca = Has(a.Hits.Where(h => !h.BySynonym).Take(contextNorms));
        var cb = Has(b.ContextHits(contextNorms, 3));
        top5Off += t5a ? 1 : 0; top5On += t5b ? 1 : 0; ctxOff += ca ? 1 : 0; ctxOn += cb ? 1 : 0;
        if (b.Terms.Count > 0) matched++;
        var terms = b.Terms.Count == 0 ? "—" : string.Join("; ", b.Terms.Select(t => $"«{t.Matched}» → {t.Term}"));
        string Mark(bool x) => x ? "да" : "нет";
        sb.AppendLine($"| {q.Id} | {q.Lang} | {q.Question} | {string.Join(", ", q.Expected)} | {terms} | {Mark(t5a)} / {Mark(t5b)} | {Mark(ca)} / {Mark(cb)}{(cb && !ca ? " ✓" : "")} |");
    }
    var head = $"Вопросов: {questions.Count}; слова словаря найдены в {matched}. Нужная норма в первых 5: без словаря {top5Off}, со словарём {top5On}. " +
        $"Среди норм консультации (первые {contextNorms} найденных + нормы словаря): без словаря {ctxOff}, со словарём {ctxOn}.";
    await File.WriteAllTextAsync(Path.Combine(dir, "synonyms.md"), head + Environment.NewLine + Environment.NewLine + sb);
    Console.WriteLine(head);
    Console.WriteLine(sb.ToString());
}

// Переписывание вопроса: none — выключено; ollama:<модель> — как на сайте; file:<путь> — готовые ответы
// (вопрос → запрос), например переписанные Claude Haiku чистым запуском по подписке
IQueryRewriter? CreateRewriter(string source)
{
    if (source is "0" or "none" or "off" or "") return null;
    // Claude через платный API — только с согласия владельца (замер «потолка» 07.11.2026, предел $1): счётчик стоимости
    if (source.StartsWith("anthropic:", StringComparison.OrdinalIgnoreCase))
    {
        // GESETZPORTAL_REWRITE_PROMPT=Norms — термины и до 5 норм-кандидатов (замер 07.11.2026)
        var rewriteOptions = new QueryRewriteOptions { Provider = "Anthropic", Model = source["anthropic:".Length..], TimeoutSeconds = 60,
            Prompt = Environment.GetEnvironmentVariable("GESETZPORTAL_REWRITE_PROMPT") ?? "Default" };
        return new QueryRewriter(rewriteOptions, NullLogger<QueryRewriter>.Instance, _ => new CostLimitedChatModel(
            GesetzPortal.Ai.DependencyInjection.CreateModel(new ConsultationOptions
            {
                Provider = "Anthropic", Model = rewriteOptions.Model, MaxAnswerTokens = 140, Think = "false", Effort = "low",
            })));
    }
    if (source.StartsWith("ollama-short:", StringComparison.OrdinalIgnoreCase))
        return new QueryRewriter(new QueryRewriteOptions { Provider = "Ollama", Model = source["ollama-short:".Length..], Prompt = "Short" },
            NullLogger<QueryRewriter>.Instance);
    if (source.StartsWith("ollama:", StringComparison.OrdinalIgnoreCase))
        return new QueryRewriter(new QueryRewriteOptions { Provider = "Ollama", Model = source["ollama:".Length..],
            Prompt = Environment.GetEnvironmentVariable("GESETZPORTAL_REWRITE_PROMPT") ?? "Default" },
            NullLogger<QueryRewriter>.Instance);
    // file-norms:<путь> — сохранённые ответы модели с нормами-кандидатами ({вопрос: {query, norms}}): повтор замера без
    // платного API (подбор порога S21)
    if (source.StartsWith("file-norms:", StringComparison.OrdinalIgnoreCase))
        return new FixedNormsRewriter(JsonSerializer.Deserialize<Dictionary<string, CachedRewrite>>(File.ReadAllText(source["file-norms:".Length..]), json)!);
    if (source.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        return new FixedRewriter(JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(source["file:".Length..]), json)!);
    throw new ArgumentException($"Источник переписывания: none | ollama:<модель> | file:<путь>, а не «{source}»");
}

// Поиск с разными источниками переписывания: нужная норма в первых 5 и среди норм консультации
// (6 найденных; 6 найденных + до 3 норм словаря). Отчёт — rewrite.md в папке.
async Task RewriteEvalAsync(string questionFile, IReadOnlyList<string> sources)
{
    var questions = questionFile.Split(',').SelectMany(f => JsonSerializer.Deserialize<List<QuestionItem>>(File.ReadAllText(f), json)!)
        .Where(q => !q.ExpectNoBasis).ToList();
    var client = new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(embeddingOptions), embeddingOptions);
    var variants = sources.Select(x => x.Split('=', 2)).Select(x => (Name: x[0], Search: new LawSearch(db, client, embeddingOptions,
        new SearchOptions { UseSynonyms = true, LawImportanceWeight = importanceWeight, MainLawsBlock = mainBlock,
            // GESETZPORTAL_TRANSLATED_TITLES=0 — без «паспортов» норм на русском (S14a), для сравнения
            UseTranslatedTitles = Environment.GetEnvironmentVariable("GESETZPORTAL_TRANSLATED_TITLES") is not "0",
            // GESETZPORTAL_TYPOS=0 — без исправления опечаток (S14c), для сравнения
            UseTypoCorrection = Environment.GetEnvironmentVariable("GESETZPORTAL_TYPOS") is not "0",
            // GESETZPORTAL_PASSPORT_WEIGHT — вес паспортов по смыслу (S14a), для подбора
            TranslatedMeaningWeight = double.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_PASSPORT_WEIGHT"),
                System.Globalization.CultureInfo.InvariantCulture, out var pw) ? pw : new SearchOptions().TranslatedMeaningWeight },
        new SynonymDictionary(), NullLogger<LawSearch>.Instance, CreateRewriter(x[1])))).ToList();
    const int contextNorms = 6;

    var table = new StringBuilder();
    table.AppendLine("| № | Вопрос | Нужная норма | " + string.Join(" | ", variants.Select(v => $"{v.Name}: 5 / 6 / 6+словарь")) + " |");
    table.AppendLine("|---|---|---|" + string.Concat(variants.Select(_ => "---|")));
    var queries = new StringBuilder();
    var totals = variants.ToDictionary(v => v.Name, _ => new int[3]);
    foreach (var q in questions)
    {
        var cells = new List<string>();
        foreach (var (name, s) in variants)
        {
            // GESETZPORTAL_SEARCH_LIMIT — сколько результатов просить у поиска (на странице сайта — 20); по умолчанию 12
            var limit = int.TryParse(Environment.GetEnvironmentVariable("GESETZPORTAL_SEARCH_LIMIT"), out var l) ? l : contextNorms * 2;
            var r = await s.SearchAsync(q.Question, limit, CancellationToken.None, scope: scope);
            bool Has(IEnumerable<SearchHit> hits) => hits.Any(h => q.Expected.Contains($"{h.LawSlug}/{h.Segment}"));
            var found = r.Hits.Where(h => !h.BySynonym).ToList();
            bool[] marks = [Has(found.Take(5)), Has(found.Take(contextNorms)), Has(r.ContextHits(contextNorms, 3))];
            for (var i = 0; i < 3; i++) totals[name][i] += marks[i] ? 1 : 0;
            cells.Add(string.Join(" / ", marks.Select(m => m ? "да" : "нет")));
            if (r.Rewritten is { } rw) queries.AppendLine($"- {q.Id} {name}: {rw}");
            // GESETZPORTAL_EVAL_HITS=1 — какие нормы найдены (для разбора промахов)
            if (Environment.GetEnvironmentVariable("GESETZPORTAL_EVAL_HITS") is "1")
                queries.AppendLine($"- {q.Id} {name} найдено: " + string.Join(", ", found.Take(contextNorms).Select(h => $"{h.LawSlug}/{h.Segment}")));
        }
        table.AppendLine($"| {q.Id} | {q.Question} | {string.Join(", ", q.Expected)} | {string.Join(" | ", cells)} |");
    }

    var head = new StringBuilder();
    head.AppendLine($"Вопросов с основанием: {questions.Count}. Словарь синонимов включён.");
    head.AppendLine();
    head.AppendLine("| Вариант | Нужная норма в первых 5 | Среди 6 найденных | Среди 6 найденных + нормы словаря |");
    head.AppendLine("|---|---|---|---|");
    foreach (var (name, _) in variants)
        head.AppendLine($"| {name} | {totals[name][0]} | {totals[name][1]} | {totals[name][2]} |");
    var report = head + Environment.NewLine + table + Environment.NewLine + "Переписанные запросы:" + Environment.NewLine + Environment.NewLine + queries;
    await File.WriteAllTextAsync(Path.Combine(dir, "rewrite.md"), report);
    Console.WriteLine(report);
}

// Для чистого запуска `claude -p` (подписка): инструкции переписывания и вопросы по одному в файле
async Task RewriteExportAsync(IReadOnlyList<string> questionFiles)
{
    var prompt = questionFiles.FirstOrDefault(f => f.StartsWith("--prompt=", StringComparison.Ordinal))?["--prompt=".Length..];
    var questions = questionFiles.Where(f => !f.StartsWith("--", StringComparison.Ordinal))
        .SelectMany(f => JsonSerializer.Deserialize<List<QuestionItem>>(File.ReadAllText(f), json)!).ToList();
    Directory.CreateDirectory(Path.Combine(dir, "rewrite-prompts"));
    await File.WriteAllTextAsync(Path.Combine(dir, "rewrite-system.txt"), QueryRewritePrompt.For(prompt));
    foreach (var q in questions)
        await File.WriteAllTextAsync(Path.Combine(dir, "rewrite-prompts", $"{q.Id}.txt"), q.Question);
    await File.WriteAllTextAsync(Path.Combine(dir, "rewrite-questions.json"),
        JsonSerializer.Serialize(questions.ToDictionary(q => q.Id, q => q.Question), json));
    Console.WriteLine($"Вопросов: {questions.Count} → {Path.Combine(dir, "rewrite-prompts")}");
}

// Ответы `claude -p --output-format json` → {вопрос: очищенный запрос} (та же очистка, что на сайте)
async Task RewriteImportAsync(string rawDir, string outFile)
{
    var questions = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(dir, "rewrite-questions.json")), json)!;
    var result = new Dictionary<string, string>();
    foreach (var file in Directory.GetFiles(rawDir, "*.json").Order())
    {
        var id = Path.GetFileNameWithoutExtension(file);
        var reply = ReadClaudeJson(await File.ReadAllTextAsync(file));
        var clean = QueryRewritePrompt.Parse(reply.Text)?.Query;
        Console.WriteLine($"{id} ({reply.Duration.TotalSeconds:F1} с): {clean ?? "— непригоден"}");
        if (clean is not null && questions.TryGetValue(id, out var question)) result[question] = clean;
    }
    await File.WriteAllTextAsync(outFile, JsonSerializer.Serialize(result, json));
}

// Все ответы папки (и первые попытки до переспроса), которые определитель считает не на языке вопроса
void LangAudit()
{
    var prompts = LoadPrompts().ToDictionary(p => p.Id);
    var total = 0;
    foreach (var file in Directory.GetFiles(Path.Combine(dir, "answers"), "*.txt", SearchOption.AllDirectories).Order())
    {
        var name = Path.GetFileName(file);
        var id = name.Replace(".first.txt", "").Replace(".txt", "");
        if (!prompts.TryGetValue(id, out var p)) continue;
        total++;
        if (AnswerLanguage.IsWrong(File.ReadAllText(file), p.Lang))
            Console.WriteLine($"{Path.GetFileName(Path.GetDirectoryName(file))}/{name}: ожидается {p.Lang}, целиком {AnswerLanguage.DetectAnswer(File.ReadAllText(file)) ?? "?"}");
    }
    Console.WriteLine($"Проверено ответов: {total}");
}

List<Prompt> LoadPrompts() =>
    JsonSerializer.Deserialize<List<Prompt>>(File.ReadAllText(Path.Combine(dir, "prompts.json")), json)!;

static string SafeName(string name) =>
    string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' ? c : '-'));

record QuestionItem(string Id, string Lang, string Question, string[] Expected, bool ExpectNoBasis = false);

record PromptNorm(int NormId, string LawSlug, string Segment, string Citation, string? Title, string LawTitle);

record Prompt(string Id, string Lang, string Question, string[] Expected, bool ExpectNoBasis, List<PromptNorm> Norms, string User,
    string? SearchQuery = null);

// Готовые переписанные запросы (вопрос → запрос)
sealed class FixedRewriter(Dictionary<string, string> rewrites) : IQueryRewriter
{
    public Task<QueryRewrite?> RewriteAsync(string query, CancellationToken ct) =>
        Task.FromResult(rewrites.TryGetValue(query, out var r) ? new QueryRewrite(true, r) : null);
}

sealed class FixedNormsRewriter(Dictionary<string, CachedRewrite> rewrites) : IQueryRewriter
{
    public Task<QueryRewrite?> RewriteAsync(string query, CancellationToken ct) =>
        Task.FromResult(rewrites.TryGetValue(query, out var r) && r.Query is not null ? new QueryRewrite(true, r.Query, r.Norms) : null);
}

record CachedRewrite(string? Query, string? Norms);

record Review(string Id, string Model, string Verdict, string Comment);

record Meta(int? InputTokens, int? OutputTokens, double Seconds, string? StopReason);

record Row(Prompt Prompt, ConsultationStatus Status, bool StatusOk, bool ExpectedInContext, bool ExpectedCited, bool RefusedWithCitations,
    double Seconds, IReadOnlyList<CheckedCitation> All, string? AnswerLang, bool WrongLanguage, string? FirstLang,
    IReadOnlyList<string> FirstPerson);
