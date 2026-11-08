using GesetzPortal.Ai.Consultation;
using GesetzPortal.Ai.Translation;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Reading;
using GesetzPortal.Tests.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GesetzPortal.Tests.Translation;

/// <summary>Перевод заголовков (Q22): разбор ответа модели, проверка переводов программой, предел стоимости.</summary>
public class TitleTranslatorTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly Language Ru = SupportedLanguages.All.Single(l => l.Code == "ru");

    /// <summary>Поддельная модель: отвечает переводом «[ru] …» на каждую строку и считает токены.</summary>
    private sealed class FakeModel(Func<string, string>? translate = null, Exception? fail = null) : IChatModel
    {
        public int Calls;
        public readonly System.Collections.Concurrent.ConcurrentBag<string> Requests = [];
        public string Name => "fake";

        public Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            Requests.Add(user);
            if (fail is not null) throw fail;
            var lines = user.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(l => !l.StartsWith("Statute:") && !l.StartsWith("Target language:") && !l.StartsWith("Glossary:")).Select(l =>
            {
                var n = l[..l.IndexOf('.')];
                var heading = l[(l.IndexOf('|') + 1)..].Trim();
                return $"{n}. {(translate ?? (h => "перевод " + h.Length))(heading)}";
            });
            return Task.FromResult(new ChatReply(string.Join('\n', lines), 1000, 1000, TimeSpan.Zero, "end_turn"));
        }
    }

    private static TitleTranslator Translator(FakeModel model, decimal maxUsd = 10m, int batch = 100) =>
        new(model, new TitleTranslationOptions { BatchSize = batch, Parallelism = 1 }, new TranslationBudget(maxUsd, 0.10m, 0.50m));

    [Fact]
    public void Numbered_reply_is_parsed()
    {
        var parsed = TitleTranslator.Parse("1. Обычное расторжение договора найма\n2) «Залог»\nлишняя строка\n3. Сроки");
        Assert.Equal("Обычное расторжение договора найма", parsed[1]);
        Assert.Equal("Залог", parsed[2]);
        Assert.Equal(3, parsed.Count);
    }

    [Theory]
    [InlineData("Frist, Form und Begründung der Rechtsbeschwerde", "Срок, форма и обоснование right-жалобы", false)] // сбой Sonnet в пробе
    [InlineData("Ordentliche Kündigung des Vermieters", "Обычное расторжение договора найма арендодателем", true)]
    [InlineData("Anwendung des § 13 EGBGB", "Применение § 13 EGBGB", true)]   // сокращение из заголовка — можно
    [InlineData("Kündigung", "", false)]
    [InlineData("Kündigung", "Kündigung", false)]                              // не переведено
    [InlineData("Zuständigkeit", "Компетенция / Подсудность", false)]          // два варианта
    [InlineData("Verfahren im ersten Rechtszug", "Книга 2. Производство в суде первой инстанции", false)]   // обозначение раздела
    [InlineData("Datenübermittlung", "Глава 2. Регистр › Раздел 2. Передача данных", false)]                 // путь раздела
    [InlineData("Teil 2 Allgemeine Vorschriften", "Часть 2. Общие положения", true)]                          // обозначение есть в заголовке
    [InlineData("Vergütung/Auslagen", "Вознаграждение / расходы", true)]
    // D66c: немецкое слово в скобках, которого требует глоссарий, — другая форма слова из заголовка
    [InlineData("Bestellung eines Vormunds", "Назначение опекуна (Vormund)", true)]
    [InlineData("Mittellosigkeit des Betreuten", "Отсутствие средств у лица под правовым попечением (Betreuter)", true)]
    [InlineData("Ende der Pflegschaft", "Окончание опеки (Vormundschaft)", false)]   // чужое немецкое слово — нет
    public void Translation_is_checked(string source, string translation, bool ok) =>
        Assert.Equal(ok, TitleTranslator.Check(source, translation, Ru) is null);

    [Fact]
    public async Task Translations_are_returned_and_tokens_counted()
    {
        var model = new FakeModel();
        var budget = new TranslationBudget(10m, 0.10m, 0.50m);
        var translator = new TitleTranslator(model, new TitleTranslationOptions { BatchSize = 2, Parallelism = 1 }, budget);
        var run = await translator.TranslateAsync([new("Mietminderung", "BGB"), new("Kaution", "BGB"), new("Inkrafttreten", "BGB")], Ru, CancellationToken.None);
        Assert.Equal(3, run.Translations.Count);
        Assert.Equal(2, model.Calls);
        Assert.Equal(2000, budget.InputTokens);
        Assert.Equal(0.0012m, budget.SpentUsd);   // 2 000 × $0,10 + 2 000 × $0,50 за 1 млн
    }

    [Theory]
    [InlineData("BGB | Правление и представительство", "Правление и представительство")]
    [InlineData(" bgb |Правление", "Правление")]
    [InlineData("Правление и представительство", "Правление и представительство")]
    [InlineData("GO-BT 2025 | Совет старейшин", "Совет старейшин")]   // изменённая подсказка (прогон 03.11.2026)
    [InlineData("SprengV, § 2 | Безопасные расстояния", "Безопасные расстояния")]
    public void Echoed_context_is_cut_off(string reply, string expected) =>
        Assert.Equal(expected, TitleTranslator.WithoutContext(reply));

    [Fact]
    public async Task Echoed_context_in_reply_is_accepted_and_rejections_are_counted()
    {
        var model = new FakeModel(h => h == "Bad" ? "right" : "X | хорошо");
        var run = await Translator(model).TranslateAsync([new("Good", "X"), new("Bad", "X")], Ru, CancellationToken.None);
        Assert.Equal("хорошо", run.Translations["Good"]);
        var reason = Assert.Single(run.Rejected!);
        Assert.Equal("латинское слово", reason.Reason);
        Assert.Equal(2, reason.Count);   // первая попытка и повтор
    }

    /// <summary>Перевод с учётом закона: пакет — заголовки одного закона, первая строка запроса — закон, ключ — закон + текст.</summary>
    [Fact]
    public async Task Titles_in_law_context_are_batched_per_statute()
    {
        var model = new FakeModel(h => "перевод");
        var run = await Translator(model).TranslateAsync(
        [
            new("Besteller", "Buch 2 › Titel 9 Werkvertrag und ähnliche Verträge", "bgb", "BGB — Bürgerliches Gesetzbuch"),
            new("Besteller", "Erster Abschnitt", "hgb", "HGB — Handelsgesetzbuch"),
            new("Kündigung", "Buch 2 › Titel 5 Mietvertrag", "bgb", "BGB — Bürgerliches Gesetzbuch"),
        ], Ru, CancellationToken.None);
        Assert.Equal(2, model.Calls);
        Assert.All(model.Requests, r => Assert.StartsWith("Target language: Russian\nStatute: ", r));
        var bgb = Assert.Single(model.Requests, r => r.Contains("BGB —"));
        Assert.Contains("1. Buch 2 › Titel 9 Werkvertrag und ähnliche Verträge | Besteller", bgb);
        Assert.Equal(["bgb\nBesteller", "bgb\nKündigung", "hgb\nBesteller"], run.Translations.Keys.Order());
    }

    /// <summary>
    /// Предел стоимости (решение владельца: $1 за ежедневный прогон): что не успело — не теряется, следующий прогон берёт
    /// ровно остаток. Живая проверка на базе (украинский — переводов на него нет), в транзакции — откатывается.
    /// </summary>
    [SearchQualityFact]
    public async Task Budget_stop_leaves_the_rest_for_the_next_run()
    {
        var connection = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
        await using var db = new GesetzPortalDbContext(new DbContextOptionsBuilder<GesetzPortalDbContext>()
            .UseNpgsql(connection, npgsql => npgsql.UseVector()).Options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var options = new TitleTranslationOptions { Languages = ["uk"], Scope = "Core", ContextScope = "Core", SectionScope = "Core", IncludeLawTitles = false, Parallelism = 1 };
        var model = new FakeModel();
        TitleTranslationSync Sync() => new(db, options, NullLogger<TitleTranslationSync>.Instance, _ => model);

        var first = Assert.Single(await Sync().RunAsync(CancellationToken.None, maxCostUsd: 0.01m));
        output.WriteLine($"1-й прогон: нужно {first.Needed}, переведено {first.Translated}, осталось {first.Remaining}, ${first.CostUsd}");
        Assert.True(first.StoppedByBudget);
        Assert.Equal(TitleTranslationSync.General, first.Kind);
        Assert.InRange(first.Translated, 1, first.Needed - 1);
        Assert.Equal(first.Needed - first.Translated, first.Remaining);

        var second = await Sync().RunAsync(CancellationToken.None, maxCostUsd: 10m);
        var general = second.Single(s => s.Kind == TitleTranslationSync.General);
        output.WriteLine($"2-й прогон: нужно {general.Needed}, переведено {general.Translated}; с учётом закона — {second[^1].Translated}");
        Assert.Equal(first.Remaining, general.Needed);
        Assert.Equal(0, general.Remaining);
        Assert.False(general.StoppedByBudget);
        var inLaw = second.Single(s => s.Kind == TitleTranslationSync.InLawContext);
        Assert.Equal(0, inLaw.Remaining);
        var sections = second.Single(s => s.Kind == TitleTranslationSync.Sections);
        Assert.InRange(sections.Translated, 1, sections.Needed);   // тексты, совпавшие с заголовком нормы этого закона, — уже есть
        Assert.Equal(inLaw.Translated + sections.Translated, await db.TitleTranslations.CountAsync(t => t.LanguageCode == "uk" && t.LawSlug != ""));
        await transaction.RollbackAsync();
    }

    /// <summary>Глоссарий (решение владельца 03.11.2026): в пакет — переводы только тех терминов, что есть в его заголовках.</summary>
    [Fact]
    public async Task Glossary_terms_found_in_the_batch_are_sent_to_the_model()
    {
        var model = new FakeModel();
        var glossary = new Dictionary<string, string> { ["Kündigung"] = "расторжение", ["Kaution"] = "залог", ["Erbschein"] = "свидетельство о наследстве" };
        var translator = new TitleTranslator(model, new TitleTranslationOptions { Parallelism = 1 }, new TranslationBudget(10m, 0.1m, 0.5m), glossary);
        await translator.TranslateAsync([new("Kündigungsfrist", "BGB"), new("Kaution", "BGB")], Ru, CancellationToken.None);
        var request = Assert.Single(model.Requests);
        Assert.Contains("Glossary: Kaution = залог; Kündigung = расторжение", request);
        Assert.DoesNotContain("Erbschein", request);
    }

    /// <summary>
    /// Правила перевода (решение владельца 03.11.2026): «Leistungen» — только в социальном праве; «Land, Landes-» — везде,
    /// но не «Landgericht» и «Landwirtschaft».
    /// </summary>
    [Theory]
    [InlineData("Leistungen", "sgb-xii", "leistungen-sozialrecht", true)]
    [InlineData("Leistungen", "bgb", "leistungen-sozialrecht", false)]
    [InlineData("Leistungsberechtigte", "sgb-xii", "leistungen-sozialrecht", true)]   // составное слово (замер 04.11.2026)
    [InlineData("Art der Leistung", "SGB II", "leistungen-sozialrecht", true)]   // общий перевод: закон — в подсказке
    [InlineData("Kostenerstattung auf Landesebene", "sgb-xii", "land", true)]
    [InlineData("Zuständigkeit der Länder", "gg", "land", true)]
    [InlineData("Landgericht", "zpo", "land", false)]
    [InlineData("Landwirtschaftliche Betriebe", "estg", "land", false)]
    // Правила из проверок содержания 08.11.2026 (D66b, D66c)
    [InlineData("Entlassung des Betreuers", "bgb", "betreuung", true)]
    [InlineData("Mitteilungen an das Betreuungsgericht", "famfg", "betreuung", true)]
    [InlineData("Auswahl des Vormunds", "bgb", "vormundschaft", true)]
    [InlineData("Pflegschaft für Minderjährige", "bgb", "pflegschaft", true)]
    [InlineData("Beitragssatz der Pflegeversicherung", "sgb-xi", "pflegschaft", false)]
    [InlineData("Fahrlässige Tötung", "stgb", "toetung", true)]
    [InlineData("Fahrlässige Tötung", "owig", "toetung", false)]
    [InlineData("Ladung des Angeklagten", "stpo", "angeklagter", true)]
    [InlineData("Terminsbestimmung", "zpo", "termin", true)]
    public void Translation_rules_apply_by_word_and_law(string heading, string law, string ruleId, bool applies)
    {
        var rule = TranslationGlossary.Load().Rules.Single(r => r.Id == ruleId);
        var source = law.Contains(' ') ? new TitleSource(heading, law) : new TitleSource(heading, "x", law, law.ToUpperInvariant());
        Assert.Equal(applies, rule.AppliesTo(source));
    }

    [Fact]
    public async Task Translation_rule_hint_is_sent_with_the_batch()
    {
        var model = new FakeModel();
        var translator = new TitleTranslator(model, new TitleTranslationOptions { Parallelism = 1 }, new TranslationBudget(10m, 0.1m, 0.5m),
            rules: TranslationGlossary.Load());
        await translator.TranslateAsync([new("Kostenerstattung auf Landesebene", "x", "sgb-xii", "SGB XII"), new("Leistungen", "x", "sgb-xii", "SGB XII")], Ru, CancellationToken.None);
        var request = Assert.Single(model.Requests);
        Assert.Contains("Leistungen = пособия, выплаты", request);
        Assert.Contains("федеральная земля", request);
    }

    [Fact]
    public async Task Failed_check_is_retried_once_then_left_untranslated()
    {
        var model = new FakeModel(h => h == "Bad" ? "right" : "хорошо");
        var run = await Translator(model).TranslateAsync([new("Good", "X"), new("Bad", "X")], Ru, CancellationToken.None);
        Assert.Single(run.Translations);
        Assert.Equal(["Bad"], run.Failed);
        Assert.Equal(2, model.Calls);
    }

    [Fact]
    public async Task Budget_limit_stops_translation()
    {
        var model = new FakeModel();
        var sources = Enumerable.Range(1, 50).Select(i => new TitleSource($"Titel {i}", "X")).ToList();
        // Каждый запрос — $0,0006; предел $0,001 пропускает только первый
        var run = await Translator(model, maxUsd: 0.001m, batch: 10).TranslateAsync(sources, Ru, CancellationToken.None);
        Assert.True(run.StoppedByBudget);
        Assert.Equal(1, model.Calls);
        Assert.Equal(10, run.Translations.Count);
    }

    [Fact]
    public async Task Api_error_stops_without_exception()
    {
        var model = new FakeModel(fail: new InvalidOperationException("GESETZPORTAL_ANTHROPIC_API_KEY не задан"));
        var run = await Translator(model).TranslateAsync([new("Kaution", "BGB")], Ru, CancellationToken.None);
        Assert.Empty(run.Translations);
        Assert.Contains("GESETZPORTAL_ANTHROPIC_API_KEY", run.Error);
    }

    [Fact]
    public void Same_text_with_different_spaces_has_one_key() =>
        Assert.Equal(TitleTranslations.Hash("Ordentliche  Kündigung "), TitleTranslations.Hash("Ordentliche Kündigung"));
}
