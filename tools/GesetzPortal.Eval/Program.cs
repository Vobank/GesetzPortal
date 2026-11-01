// Проба консультации (шаг 6). Не часть сайта; запускается вручную.
//
//   dotnet run --project tools/GesetzPortal.Eval -- prepare <папка> <вопросы.json> [<вопросы.json> …]
//       (повторный запуск добавляет только новые вопросы, готовые запросы не меняются)
//       поиск норм и одинаковые запросы для всех моделей: prompts.json, system.txt, prompts/<id>.txt
//   dotnet run --project tools/GesetzPortal.Eval -- run <папка> <Ollama|Anthropic> <модель>
//       ответы модели в answers/<модель>/<id>.txt (уже готовые пропускаются)
//   dotnet run --project tools/GesetzPortal.Eval -- import-claude <папка> <имя>
//       ответы чистого запуска `claude -p --output-format json` (answers-raw/<имя>/<id>.json) в общий вид
//   dotnet run --project tools/GesetzPortal.Eval -- score <папка>
//       статус ответа, проверка ссылок по базе, сравнение моделей: report.md, answers-<модель>.md;
//       если в папке есть review.json — отдельный раздел «Оценка Claude Code» (не программа, проверит юрист)
//
// База: GESETZPORTAL_DB или строка разработки по умолчанию; Ollama: http://127.0.0.1:11434.
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using GesetzPortal.Ai;
using GesetzPortal.Ai.Consultation;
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

if (args.Length < 2)
{
    Console.WriteLine("Команды: prepare <папка> <вопросы.json>… | run <папка> <Ollama|Anthropic> <модель> | score <папка>");
    return 1;
}

var dir = Path.GetFullPath(args[1]);
Directory.CreateDirectory(dir);

var connection = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
    ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
await using var db = new GesetzPortalDbContext(new DbContextOptionsBuilder<GesetzPortalDbContext>()
    .UseNpgsql(connection, npgsql => npgsql.UseVector())
    .Options);

var embeddingOptions = new EmbeddingOptions();
var search = new LawSearch(db, new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(embeddingOptions), embeddingOptions),
    embeddingOptions, NullLogger<LawSearch>.Instance);

switch (args[0])
{
    case "prepare":
        await PrepareAsync(args.Skip(2).ToList());
        return 0;
    case "run":
        await RunAsync(args[2], args[3]);
        return 0;
    case "score":
        await ScoreAsync();
        return 0;
    case "import-claude":
        await ImportClaudeAsync(args[2]);
        return 0;
    default:
        Console.WriteLine($"Неизвестная команда {args[0]}");
        return 1;
}

async Task PrepareAsync(IReadOnlyList<string> questionFiles)
{
    var options = new ConsultationOptions();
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
            context.User));
        await File.WriteAllTextAsync(Path.Combine(dir, "prompts", $"{q.Id}.txt"), context.User);
        Console.WriteLine($"{q.Id}: {string.Join(", ", context.Norms.Select(n => n.Citation))}");
    }

    await File.WriteAllTextAsync(Path.Combine(dir, "system.txt"), ConsultationPrompt.System);
    await File.WriteAllTextAsync(Path.Combine(dir, "prompts.json"), JsonSerializer.Serialize(prompts, json));
    Console.WriteLine($"Запросов: {prompts.Count} → {dir}");
}

async Task RunAsync(string provider, string modelName)
{
    var options = new ConsultationOptions { Provider = provider, Model = modelName };
    var model = DependencyInjection.CreateModel(options);
    var prompts = LoadPrompts();
    var outDir = Path.Combine(dir, "answers", SafeName(model.Name));
    Directory.CreateDirectory(outDir);
    var system = await File.ReadAllTextAsync(Path.Combine(dir, "system.txt"));

    foreach (var p in prompts)
    {
        var file = Path.Combine(outDir, $"{p.Id}.txt");
        if (File.Exists(file)) continue;

        var reply = await model.CompleteAsync(system, p.User, CancellationToken.None);
        await File.WriteAllTextAsync(file, reply.Text);
        await File.WriteAllTextAsync(Path.Combine(outDir, $"{p.Id}.meta.json"), JsonSerializer.Serialize(
            new Meta(reply.InputTokens, reply.OutputTokens, Math.Round(reply.Duration.TotalSeconds, 1), reply.StopReason), json));
        Console.WriteLine($"{p.Id}: {reply.Duration.TotalSeconds:F0} с, {reply.OutputTokens} токенов");
    }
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
    report.AppendLine("| Модель | Статус верный | Нужная норма в найденных | Нужная норма в ответе | Отказ без основания | Отказ, но со ссылками | Ответ не на языке вопроса | Время, с (сред.) |");
    report.AppendLine("|---|---|---|---|---|---|---|---|");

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

            var norms = p.Norms.Select(n => new ContextNorm(n.NormId, n.LawSlug, n.Segment, n.Citation, n.Title, n.LawTitle, "")).ToList();
            var context = new ConsultationContext(p.Question, norms, ConsultationPrompt.System, p.User);
            var result = await service.EvaluateAsync(context, modelDir,
                new ChatReply(text, meta?.InputTokens, meta?.OutputTokens, TimeSpan.FromSeconds(meta?.Seconds ?? 0), meta?.StopReason),
                CancellationToken.None);

            var key = (string slug, string segment) => $"{slug}/{segment}";
            var expectedInContext = p.Expected.Any(e => p.Norms.Any(n => key(n.LawSlug, n.Segment) == e));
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
                AnswerLang: GuessLanguage(text));
            rows.Add(row);

            answers.AppendLine($"## {p.Id} ({p.Lang}) — {p.Question}");
            answers.AppendLine();
            answers.AppendLine($"Найдено: {string.Join(", ", p.Norms.Select(n => n.Citation))}. Ожидается: {(p.ExpectNoBasis ? "отказ" : string.Join(", ", p.Expected))}.");
            answers.AppendLine($"Программа: статус {result.Status}{(statusOk ? "" : " ✗")}" +
                (row.WrongLanguage ? $", язык ответа {row.AnswerLang} вместо {p.Lang} ✗" : "") + ". Ссылки: " +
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
            $"{rows.Count(r => r.WrongLanguage)}{(rows.Any(r => r.WrongLanguage) ? $" ({string.Join(", ", rows.Where(r => r.WrongLanguage).Select(r => $"{r.Prompt.Id}: {r.AnswerLang}"))})" : "")} | " +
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

// Грубое определение языка ответа (правило 3: отвечать на языке вопроса). Немецкие цитаты в кавычках и скобках
// не считаются; кириллица — по буквам, латиница — по частым служебным словам. null — не удалось определить.
static string? GuessLanguage(string text)
{
    var body = System.Text.RegularExpressions.Regex.Replace(text, @"„[^“”""]*[“”""]|""[^""]*""|«[^»]*»|\([^)]*\)|^STATUS:.*$|^Normen:.*$", " ",
        System.Text.RegularExpressions.RegexOptions.Multiline);
    var cyrillic = body.Count(c => c is >= 'а' and <= 'я' or >= 'А' and <= 'Я' or 'і' or 'ї' or 'є' or 'ґ' or 'ё');
    if (cyrillic > 30)
    {
        var uk = body.Count(c => c is 'і' or 'ї' or 'є' or 'ґ' or 'І' or 'Ї' or 'Є');
        var ru = body.Count(c => c is 'ы' or 'э' or 'ъ' or 'ё' or 'Ы' or 'Э');
        return uk > ru ? "uk" : "ru";
    }
    var words = System.Text.RegularExpressions.Regex.Matches(body.ToLowerInvariant(), @"\p{L}+").Select(m => m.Value).ToList();
    string[] de = ["der", "die", "das", "und", "ist", "nicht", "nach", "wenn", "mit", "eine", "ein", "zu", "den", "des", "auf", "für", "sich", "oder", "werden"];
    string[] en = ["the", "and", "is", "of", "to", "a", "if", "not", "in", "for", "be", "under", "this", "with", "are", "or"];
    string[] tr = ["ve", "bir", "bu", "için", "ile", "olarak", "veya", "göre", "değil", "olan", "ise", "da", "de", "kadar", "en"];
    var scores = new Dictionary<string, int>
    {
        ["de"] = words.Count(de.Contains), ["en"] = words.Count(en.Contains), ["tr"] = words.Count(tr.Contains),
    };
    var best = scores.MaxBy(kv => kv.Value);
    return best.Value >= 5 ? best.Key : null;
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
        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(file));
        var root = doc.RootElement;
        var id = Path.GetFileNameWithoutExtension(file);
        var text = root.GetProperty("result").GetString() ?? "";
        var usage = root.GetProperty("usage");
        int Int(string name) => usage.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
        var input = Int("input_tokens") + Int("cache_creation_input_tokens") + Int("cache_read_input_tokens");
        var seconds = root.TryGetProperty("duration_ms", out var d) ? Math.Round(d.GetDouble() / 1000, 1) : 0;
        var stop = root.TryGetProperty("stop_reason", out var s) ? s.GetString() : null;
        await File.WriteAllTextAsync(Path.Combine(outDir, $"{id}.txt"), text);
        await File.WriteAllTextAsync(Path.Combine(outDir, $"{id}.meta.json"),
            JsonSerializer.Serialize(new Meta(input, Int("output_tokens"), seconds, stop), json));
    }
    Console.WriteLine($"Импортировано: {Directory.GetFiles(outDir, "*.txt").Length}");
}

List<Prompt> LoadPrompts() =>
    JsonSerializer.Deserialize<List<Prompt>>(File.ReadAllText(Path.Combine(dir, "prompts.json")), json)!;

static string SafeName(string name) =>
    string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' ? c : '-'));

record QuestionItem(string Id, string Lang, string Question, string[] Expected, bool ExpectNoBasis = false);

record PromptNorm(int NormId, string LawSlug, string Segment, string Citation, string? Title, string LawTitle);

record Prompt(string Id, string Lang, string Question, string[] Expected, bool ExpectNoBasis, List<PromptNorm> Norms, string User);

record Review(string Id, string Model, string Verdict, string Comment);

record Meta(int? InputTokens, int? OutputTokens, double Seconds, string? StopReason);

record Row(Prompt Prompt, ConsultationStatus Status, bool StatusOk, bool ExpectedInContext, bool ExpectedCited, bool RefusedWithCitations,
    double Seconds, IReadOnlyList<CheckedCitation> All, string? AnswerLang)
{
    public bool WrongLanguage => AnswerLang is not null && AnswerLang != Prompt.Lang;
}
