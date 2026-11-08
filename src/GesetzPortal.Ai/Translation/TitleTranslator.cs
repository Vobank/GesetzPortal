using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using GesetzPortal.Ai.Consultation;
using GesetzPortal.Core.Localization;

namespace GesetzPortal.Ai.Translation;

/// <summary>Настройки автоматического перевода заголовков (секция "TitleTranslation", Q22).</summary>
public sealed class TitleTranslationOptions
{
    public const string Section = "TitleTranslation";

    /// <summary>
    /// Переводить ли новые и изменённые заголовки после ежедневного импорта. Платно (API) — по умолчанию выключено,
    /// включает владелец (решение 03.11.2026: Claude Haiku 5.5, предел стоимости <see cref="MaxCostUsd"/>).
    /// </summary>
    public bool Enabled { get; set; }

    public string Provider { get; set; } = "Anthropic";
    public string Model { get; set; } = "claude-haiku-5-5";
    public string Effort { get; set; } = "low";

    /// <summary>Языки перевода: пока только русский — он один виден на сайте кроме немецкого (L2).</summary>
    public string[] Languages { get; set; } = ["ru"];

    /// <summary>Какие заголовки: Core — 22 закона ядра, Main — 36 главных, All — все законы.</summary>
    public string Scope { get; set; } = "Core";

    /// <summary>Переводить и названия законов (для «Все законы»).</summary>
    public bool IncludeLawTitles { get; set; } = true;

    /// <summary>
    /// Законы, заголовки которых переводятся ещё и с учётом закона и раздела оглавления (свой перевод для каждого закона):
    /// Core — 22 закона ядра (решение владельца 03.11.2026), None — не переводить так.
    /// </summary>
    public string ContextScope { get; set; } = "Core";

    /// <summary>
    /// Законы, у которых переводятся названия разделов оглавления («Buch 2 Recht der Schuldverhältnisse»), с учётом закона
    /// и вышестоящих разделов (решение владельца 03.11.2026): All — все, Core, Main, None — не переводить.
    /// </summary>
    public string SectionScope { get; set; } = "All";

    /// <summary>
    /// Передавать модели переводы терминов глоссария, которые встречаются в заголовках пакета (решение владельца
    /// 03.11.2026: «чтобы термины совпадали»).
    /// </summary>
    public bool UseGlossary { get; set; } = true;

    /// <summary>Какие проходы делать: General, InLaw, Sections через запятую; пусто — все.</summary>
    public string Passes { get; set; } = "";

    /// <summary>
    /// Переводить заново, даже если перевод в базе есть, и писать не в базу, а в этот файл JSON — для сравнения вариантов
    /// (Sonnet против Haiku, 03.11.2026). Пусто — обычный режим.
    /// </summary>
    public string ExportFile { get; set; } = "";

    /// <summary>
    /// Перевести заново заголовки, к которым относится правило из <c>translation-glossary.json</c> (например, после нового
    /// правила «Land = федеральная земля»), и заменить их переводы в базе.
    /// </summary>
    public bool RetranslateGlossaryMatches { get; set; }

    public int BatchSize { get; set; } = 100;
    public int Parallelism { get; set; } = 4;

    /// <summary>Жёсткий предел стоимости одного прогона, $: дальше перевод не продолжается.</summary>
    public decimal MaxCostUsd { get; set; } = 10m;

    /// <summary>Цены, $ за 1 млн токенов (Claude Haiku 5.5 на 06.10.2026, запросы до 100 тыс. токенов).</summary>
    public decimal InputPricePerMTok { get; set; } = 0.10m;
    public decimal OutputPricePerMTok { get; set; } = 0.50m;
}

/// <summary>
/// Заголовок для перевода: немецкий текст и подсказка, откуда он (сокращение закона, «Gesetz» или раздел оглавления).
/// <paramref name="LawSlug"/> и <paramref name="Statute"/> — перевод для одного закона: в запросе первая строка — закон.
/// </summary>
public sealed record TitleSource(string Text, string Context, string? LawSlug = null, string? Statute = null)
{
    /// <summary>Ключ результата: немецкий текст (общий перевод) или закон + текст.</summary>
    public string Id => LawSlug is null ? Text : $"{LawSlug}\n{Text}";
}

/// <summary>Учёт стоимости по ответам API (реальные токены) и жёсткий предел.</summary>
public sealed class TranslationBudget(decimal maxUsd, decimal inputPerMTok, decimal outputPerMTok)
{
    private long _input, _output;
    private readonly Lock _lock = new();

    public long InputTokens { get { lock (_lock) return _input; } }
    public long OutputTokens { get { lock (_lock) return _output; } }
    public decimal SpentUsd { get { lock (_lock) return Cost(_input, _output); } }
    public decimal MaxUsd => maxUsd;

    /// <summary>Можно ли сделать ещё запрос: потраченное плюс оценка следующего запроса не выше предела.</summary>
    public bool CanSpend(decimal nextEstimateUsd) { lock (_lock) return Cost(_input, _output) + nextEstimateUsd <= maxUsd; }

    public void Add(int? input, int? output) { lock (_lock) { _input += input ?? 0; _output += output ?? 0; } }

    public decimal Cost(long input, long output) => (input * inputPerMTok + output * outputPerMTok) / 1_000_000m;
}

/// <summary>
/// Перевод немецких заголовков норм и законов на язык интерфейса языковой моделью (Q22). Пакет — до 100 заголовков
/// пронумерованными строками; ответ разбирается и каждый перевод проверяется программой (<see cref="Check"/>): не прошёл —
/// второй попыткой маленьким пакетом, снова не прошёл — без перевода (на сайте остаётся только немецкий).
/// </summary>
public sealed partial class TitleTranslator(IChatModel model, TitleTranslationOptions options, TranslationBudget budget,
    IReadOnlyDictionary<string, string>? glossary = null, TranslationGlossary? rules = null)
{
    public string ModelName => model.Name;

    /// <summary>Инструкции для модели. Проба 03.11.2026 на 30 заголовках — docs/eval/title-translation-2026-11-03/.</summary>
    public static string SystemPrompt(Language target) =>
        $"You translate headings of sections of German federal statutes and titles of German statutes into {target.EnglishName} " +
        "for a legal information website for laypeople and lawyers. Translate precisely, using established terminology for " +
        "German law in that language; keep German legal concepts recognisable (do not localise them to another country's law). " +
        "No explanations and no German words in the output, except abbreviations that appear in the heading and German terms " +
        "that the Glossary line requires in brackets (for example 'опекун (Vormund)'); write such a term in brackets only once, at its first mention. " +
        "Input: numbered lines 'N. context | heading'. The context is the statute's abbreviation or the part of the " +
        "statute's table of contents the heading belongs to; if the input starts with a line 'Statute: …', all headings " +
        "come from that statute. A line 'Glossary: …' gives the required translations of legal terms: use them. Use the statute and the context to choose the term that fits this area of law; " +
        "give one translation, not alternatives. Translate only the heading itself: do not repeat the context and do not " +
        "add a designation such as 'Buch 2', 'Abschnitt 3' or 'Titel 9' that is not part of the heading. " +
        "Output exactly one line per input: 'N. translation' — " +
        "the translation of the heading only, without the context and without the '|' sign.";

    /// <summary>Перевести заголовки; результат — <see cref="TitleSource.Id"/> → перевод (только прошедшие проверку).</summary>
    public async Task<TranslationRun> TranslateAsync(IReadOnlyList<TitleSource> sources, Language target, CancellationToken ct)
    {
        var done = new Dictionary<string, string>();
        var failed = new List<string>();
        var stoppedByBudget = false;
        string? error = null;
        var rejections = new Rejections();

        // Пакет — заголовки одного закона (для перевода с учётом закона) или общие
        var batches = sources.GroupBy(s => s.Statute ?? "").SelectMany(g => g.Chunk(Math.Max(1, options.BatchSize))).ToList();
        using var gate = new SemaphoreSlim(Math.Max(1, options.Parallelism));
        var tasks = batches.Select(async batch =>
        {
            await gate.WaitAsync(ct);
            try
            {
                if (error is not null || stoppedByBudget) return;
                if (!budget.CanSpend(EstimateUsd(batch))) { stoppedByBudget = true; return; }
                var (ok, bad) = await TranslateBatchAsync(batch, target, rejections, ct);
                // Не прошедшие проверку — второй попыткой по 10
                var retried = new Dictionary<string, string>();
                foreach (var small in bad.Chunk(10))
                {
                    if (!budget.CanSpend(EstimateUsd(small))) { stoppedByBudget = true; break; }
                    var (ok2, _) = await TranslateBatchAsync(small, target, rejections, ct);
                    foreach (var kv in ok2) retried[kv.Key] = kv.Value;
                }
                lock (done)
                {
                    foreach (var kv in ok) done[kv.Key] = kv.Value;
                    foreach (var kv in retried) done[kv.Key] = kv.Value;
                    failed.AddRange(bad.Select(b => b.Id).Where(id => !retried.ContainsKey(id)));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Нет ключа, нет кредитов, ошибка сети — дальше не идём, переведённое сохраняется
                error ??= $"{ex.GetType().Name}: {ex.Message}";
            }
            finally { gate.Release(); }
        });
        await Task.WhenAll(tasks);
        return new TranslationRun(done, failed, stoppedByBudget, error, rejections.Snapshot());
    }

    private async Task<(Dictionary<string, string> Ok, List<TitleSource> Bad)> TranslateBatchAsync(
        IReadOnlyList<TitleSource> batch, Language target, Rejections rejections, CancellationToken ct)
    {
        var user = new StringBuilder();
        // С немецкой строкой «Statute: …» модель иногда отвечала по-немецки целым пакетом (прогон 03.11.2026) — язык явно
        user.Append("Target language: ").Append(target.EnglishName).Append('\n');
        if (batch[0].Statute is { } statute) user.Append("Statute: ").Append(OneLine(statute)).Append('\n');
        // Глоссарий (решение владельца 03.11.2026): переводы терминов, которые встречаются в заголовках пакета
        var terms = GlossaryFor(batch).Select(t => $"{t.Key} = {t.Value}")
            .Concat((rules ?? TranslationGlossary.Empty).HintsFor(batch, target.Code)).ToList();
        if (terms.Count > 0)
            user.Append("Glossary: ").Append(string.Join("; ", terms)).Append('\n');
        for (var i = 0; i < batch.Count; i++)
            user.Append(i + 1).Append(". ").Append(batch[i].Context).Append(" | ").Append(OneLine(batch[i].Text)).Append('\n');

        var reply = await model.CompleteAsync(SystemPrompt(target), user.ToString(), ct);
        budget.Add(reply.InputTokens, reply.OutputTokens);

        var parsed = Parse(reply.Text);
        var ok = new Dictionary<string, string>();
        var bad = new List<TitleSource>();
        for (var i = 0; i < batch.Count; i++)
        {
            if (parsed.TryGetValue(i + 1, out var text)) text = WithoutContext(text);
            var reason = text is not null
                ? Check(batch[i].Text, text, target)
                : reply.StopReason is { } stop && stop.Contains("max_tokens", StringComparison.OrdinalIgnoreCase)
                    ? "ответ обрезан (max_tokens)" : "нет строки в ответе";
            if (reason is null) ok[batch[i].Id] = text!;
            else
            {
                bad.Add(batch[i]);
                rejections.Add(reason, $"{batch[i].Text} → {text ?? "—"}");
            }
        }
        return (ok, bad);
    }

    /// <summary>Термины глоссария, которые есть в заголовках пакета (по вхождению: «Kündigung» и в «Kündigungsfrist»).</summary>
    public List<KeyValuePair<string, string>> GlossaryFor(IReadOnlyList<TitleSource> batch)
    {
        if (glossary is null || glossary.Count == 0) return [];
        return glossary.Where(t => batch.Any(b => b.Text.Contains(t.Key, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(t => t.Key, StringComparer.Ordinal).ToList();
    }

    /// <summary>Грубая оценка стоимости пакета до запроса: ~10 токенов на 30 знаков входа, перевод — вдвое длиннее.</summary>
    private decimal EstimateUsd(IReadOnlyList<TitleSource> batch)
    {
        var chars = batch.Sum(b => b.Text.Length + b.Context.Length + 6) + (batch[0].Statute?.Length ?? 0) + 1100;
        long input = chars / 3, output = chars * 2 / 3 + batch.Count * 6;
        return budget.Cost(input, output);
    }

    /// <summary>Ответ модели «N. перевод» → номер → перевод.</summary>
    public static Dictionary<int, string> Parse(string reply)
    {
        var result = new Dictionary<int, string>();
        foreach (var raw in reply.Split('\n'))
        {
            var m = LineRegex().Match(raw.Trim());
            if (m.Success && int.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, out var n) && !result.ContainsKey(n))
                result[n] = m.Groups[2].Value.Trim().Trim('"', '«', '»', '„', '“');
        }
        return result;
    }

    /// <summary>
    /// Модель иногда повторяет подсказку из запроса: «BGB | Правление и представительство» (прогон 03.11.2026 — у трети
    /// заголовков), в том числе изменённой — «GO-BT 2025 | …», «БНДГ | …». Всё до последнего «|» отрезается;
    /// остаток проверяет <see cref="Check"/> (немецкий без перевода, латинские слова — не пройдут).
    /// </summary>
    public static string WithoutContext(string text)
    {
        var bar = text.LastIndexOf('|');
        return bar >= 0 ? text[(bar + 1)..].Trim() : text;
    }

    /// <summary>
    /// Проверка перевода программой; null — годится, иначе причина. Не пустой; не длиннее втрое (+40 знаков); для языков
    /// не на латинице — без латинских слов из 3+ букв, которых нет в немецком заголовке (проба: «right-жалобы» у Sonnet).
    /// Немецкое слово в скобках, которого требует глоссарий («опекун (Vormund)» к «Vormunds», «(Betreuter)» к «Betreuten»),
    /// проходит, если в заголовке есть слово с тем же началом (первые 7 букв; D66c, 08.11.2026).
    /// </summary>
    public static string? Check(string source, string translation, Language target)
    {
        if (string.IsNullOrWhiteSpace(translation)) return "пусто";
        if (translation.Length > source.Length * 3 + 40) return "слишком длинно";
        if (translation.Contains('|')) return "служебный знак";
        // «Компетенция / Подсудность» — модель дала два варианта (заголовок в двух разделах закона, прогон 03.11.2026)
        if (translation.Contains(" / ") && !source.Contains('/')) return "два варианта";
        // Повтор подсказки-пути «Глава 2 › Раздел 1 …» или обозначения раздела, которого нет в заголовке (прогон 03.11.2026)
        if (translation.Contains('›') && !source.Contains('›')) return "повтор раздела";
        if (target.Code is "ru" or "uk" && DesignationRegex().IsMatch(translation) && !SourceDesignationRegex().IsMatch(source))
            return "повтор обозначения раздела";
        if (target.Code is "ru" or "uk")
        {
            foreach (Match w in LatinWordRegex().Matches(translation))
                if (!source.Contains(w.Value, StringComparison.OrdinalIgnoreCase) && !FromSource(source, w.Value))
                    return $"латинское слово «{w.Value}»";
            if (!CyrillicRegex().IsMatch(translation)) return "нет кириллицы";
        }
        return null;
    }

    /// <summary>Немецкий термин в скобках — другая форма слова из заголовка: «Betreuter» к «Betreuten» (одинаковое начало).</summary>
    private static bool FromSource(string source, string word)
    {
        if (word.Length < 6) return false;
        var stem = word[..Math.Min(word.Length, 7)];
        return LatinWordRegex().Matches(source).Any(m => m.Value.StartsWith(stem, StringComparison.OrdinalIgnoreCase));
    }

    private static string OneLine(string text) => SpacesRegex().Replace(text, " ").Trim();

    [GeneratedRegex(@"^(\d+)[.)]\s*(.+)$")]
    private static partial Regex LineRegex();

    [GeneratedRegex(@"[A-Za-zÄÖÜäöüß]{3,}")]
    private static partial Regex LatinWordRegex();

    [GeneratedRegex(@"\p{IsCyrillic}")]
    private static partial Regex CyrillicRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();

    [GeneratedRegex(@"^(книга|часть|раздел|глава|подраздел|подглава|титул|подтитул|отдел|розділ|частина|підрозділ)\s+[0-9IVXLCivxlcа-яіїє]+[a-zа-я]?\s*[.:—–-]\s", RegexOptions.IgnoreCase)]
    private static partial Regex DesignationRegex();

    [GeneratedRegex(@"^(buch|teil|abschnitt|unterabschnitt|kapitel|titel|untertitel|anlage|artikel)\s", RegexOptions.IgnoreCase)]
    private static partial Regex SourceDesignationRegex();
}

/// <summary>
/// Итог прогона: переводы, не прошедшие проверку, остановка по пределу стоимости, ошибка API, причины отказов
/// (каждая попытка: причина → сколько раз и до 3 примеров «немецкий → перевод») — для журнала импорта.
/// </summary>
public sealed record TranslationRun(IReadOnlyDictionary<string, string> Translations, IReadOnlyList<string> Failed,
    bool StoppedByBudget, string? Error, IReadOnlyList<RejectionReason>? Rejected = null);

/// <summary>Причина отказа: «латинское слово «BGB»» и т. п. Слово в кавычках отбрасывается при группировке.</summary>
public sealed record RejectionReason(string Reason, int Count, IReadOnlyList<string> Examples);

/// <summary>Сбор причин отказов из параллельных пакетов.</summary>
internal sealed class Rejections
{
    private readonly Dictionary<string, (int Count, List<string> Examples)> _items = [];
    private readonly Lock _lock = new();

    public void Add(string reason, string example)
    {
        var key = reason.Split('«')[0].Trim();
        lock (_lock)
        {
            var (count, examples) = _items.GetValueOrDefault(key, (0, []));
            if (examples.Count < 3) examples.Add($"{example} ({reason})");
            _items[key] = (count + 1, examples);
        }
    }

    public IReadOnlyList<RejectionReason> Snapshot()
    {
        lock (_lock)
            return [.. _items.OrderByDescending(kv => kv.Value.Count).Select(kv => new RejectionReason(kv.Key, kv.Value.Count, kv.Value.Examples))];
    }
}
