using Microsoft.EntityFrameworkCore;
using GesetzPortal.Core.Learning;
using GesetzPortal.Infrastructure.Learning;

namespace GesetzPortal.Tests.Learning;

/// <summary>Каталог вопросов Einbürgerungstest (E2): состав, правило «версия BAMF там, где расходится», описания картинок.</summary>
public class EinbuergerungstestCatalogTests
{
    private static readonly EinbuergerungstestCatalogData Catalog = EinbuergerungstestCatalog.Load();
    private static readonly Dictionary<string, TestQuestion> ById = Catalog.Questions.ToDictionary(q => q.Id);

    [Fact]
    public void Has_300_general_and_10_questions_per_state()
    {
        Assert.Equal(460, Catalog.Questions.Count);
        Assert.Equal(300, Catalog.Questions.Count(q => !q.IsStateQuestion));
        Assert.All(EinbuergerungstestCatalog.States, s =>
            Assert.Equal(Enumerable.Range(1, 10), Catalog.Questions.Where(q => q.State == s.Name).Select(q => q.Number)));
        Assert.Equal(Enumerable.Range(1, 300), Catalog.Questions.Where(q => !q.IsStateQuestion).Select(q => q.Number));
        Assert.Equal(460, ById.Count);
    }

    [Fact]
    public void Every_question_has_text_and_four_different_options() =>
        Assert.All(Catalog.Questions, q =>
        {
            Assert.False(string.IsNullOrWhiteSpace(q.Question), q.Id);
            Assert.Equal(TestExamRules.Options, q.Options.Count);
            Assert.All(q.Options, o => Assert.False(string.IsNullOrWhiteSpace(o), q.Id));
            Assert.Equal(4, q.Options.Distinct().Count());
            Assert.Equal(EinbuergerungstestCatalog.IdFor(q.State, q.Number), q.Id);
        });

    // Решение владельца 04.11.2026: где Anlage 1 и PDF BAMF расходятся — версия BAMF (по ней сдают)
    [Fact]
    public void Outdated_annex_answers_are_replaced_by_bamf_version()
    {
        Assert.Equal(TestQuestionSource.Bamf, ById["I-072"].Source);
        Assert.Contains("Friedrich Merz", ById["I-072"].Options);
        Assert.DoesNotContain("Olaf Scholz", ById["I-072"].Options);
        Assert.Equal(TestQuestionSource.Bamf, ById["I-073"].Source);
        Assert.Contains("CDU/CSU und AfD.", ById["I-073"].Options);
        Assert.Equal(TestQuestionSource.Anlage, ById["I-001"].Source);
        // E12: основа — Anlage 1 EinbTestV; из BAMF — только варианты ответа 72 и 73 (изменились факты)
        Assert.Equal(["I-072", "I-073"], Catalog.Questions.Where(q => q.Source == TestQuestionSource.Bamf).Select(q => q.Id));
        Assert.StartsWith("Wie heißt der jetzige Bundeskanzler/die jetzige Bundeskanzlerin", ById["I-072"].Question); // текст Anlage
        Assert.Contains("Einwohner / Einwohnerinnen", ById["I-003"].Options[0]);                                  // не BAMF-вариант
    }

    /// <summary>
    /// Вариант 2 настройки источника (D43): версия PDF BAMF в 128 вопросах, где она отличается; верный ответ, объяснение,
    /// картинки — те же; основной каталог (вариант 1) от этого не меняется.
    /// </summary>
    [Fact]
    public void Bamf_variant_switches_only_the_text()
    {
        var bamf = EinbuergerungstestCatalog.Load(TestCatalogSource.Bamf);
        Assert.Same(Catalog, EinbuergerungstestCatalog.Load(TestCatalogSource.Anlage));
        Assert.Equal(128, Catalog.Questions.Count(q => q.Bamf is not null));
        Assert.Equal(129, bamf.Questions.Count(q => q.Source == TestQuestionSource.Bamf));
        Assert.DoesNotContain("Einwohner / Einwohnerinnen", bamf.ById["I-003"].Options[0]);
        Assert.Contains("Einwohner / Einwohnerinnen", ById["I-003"].Options[0]);
        Assert.StartsWith("Wie heißt die jetzige Bundeskanzlerin/der jetzige Bundeskanzler", bamf.ById["I-072"].Question); // текст BAMF
        Assert.Equal(ById["I-072"].Options, bamf.ById["I-072"].Options);
        foreach (var q in bamf.Questions)
        {
            var main = ById[q.Id];
            Assert.Equal(main.Answer, q.Answer);
            Assert.Same(main.Explanation, q.Explanation);
            Assert.Equal(main.Options.Count, q.Options.Count);
            Assert.Equal(main.Options.Select(o => o.StartsWith("Bild ")), q.Options.Select(o => o.StartsWith("Bild ")));
        }
    }

    [Fact]
    public void Brandenburg_numbering_error_of_annex_is_fixed() =>
        Assert.Equal(("Welches ist ein Landkreis in Brandenburg?", "Für wie viele Jahre wird der Landtag in Brandenburg gewählt?"),
            (ById["BB-02"].Question, ById["BB-03"].Question));

    // Картинки до ответа юриста не показываем — у каждой есть своё короткое описание по фактам (E15, не текст BAMF);
    // у вариантов «Bild 1–4» — по описанию на вариант или одно описание с пунктами 1.–4. (карты, бюллетень)
    [Fact]
    public void Every_picture_question_has_own_short_descriptions()
    {
        var pictures = Catalog.Questions.Where(q => q.Images is not null).ToList();
        Assert.Equal(43, pictures.Count);
        Assert.Equal(11 + 2 * 16, pictures.Count);
        Assert.All(pictures, q =>
        {
            Assert.All(q.Images!, i => Assert.True(i.Description.Length > 20, q.Id));
            if (q.Options[0] == "Bild 1")
                Assert.True(q.Images!.Count == 4 && q.Images.Select(i => i.Label).SequenceEqual(["Bild 1", "Bild 2", "Bild 3", "Bild 4"])
                    || q.Images!.Count == 1 && q.Images[0].Description.Contains("4. ", StringComparison.Ordinal), q.Id);
        });
        Assert.All(Catalog.Questions.Where(q => q.Images is null), q => Assert.DoesNotContain("Bild 1", q.Options));
        Assert.Equal("© Deutscher Bundestag/Achim Melde", ById["I-055"].ImageCredit);
        // E15: коротко (карты с пунктами 1.–4. — до 60 слов, остальные — до 40)
        Assert.All(pictures.SelectMany(q => q.Images!.Select(i => (q.Id, i.Description))), x =>
            Assert.True(x.Description.Split((char[])[' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Length <= (x.Description.Contains("1. ") ? 60 : 40), x.Id));
        Assert.StartsWith("Deutschlandkarte", ById["MV-08"].Images![0].Description);
        Assert.Contains("Rauten", ById["BY-01"].Images![ById["BY-01"].Answer!.Value].Description);
    }

    // Шаг 3: ответы по каталогу BAMF; сомнительные (answerCertain = false) проверяет владелец на oet.bamf.de
    [Fact]
    public void Every_question_has_an_answer_and_few_are_uncertain()
    {
        Assert.All(Catalog.Questions, q => Assert.InRange(q.Answer ?? -1, 0, 3));
        Assert.All(Catalog.Questions, q => Assert.NotNull(q.AnswerCertain));
        Assert.InRange(Catalog.Questions.Count(q => q.AnswerCertain == false), 0, 20);
        Assert.Equal("Friedrich Merz", Answer("I-072"));
        Assert.Equal("CDU/CSU und AfD.", Answer("I-073"));
        // Проверено владельцем на oet.bamf.de 05.11.2026
        Assert.Equal("18", Answer("SL-04"));
        Assert.Equal("18", Answer("RP-04"));
    }

    // Владелец сверил 16 ответов с официальным онлайн-тестом BAMF (05.11.2026): все совпали (SL-04 — после исправления)
    [Fact]
    public void Owner_checked_answers_are_recorded_and_certain()
    {
        var checkedIds = Catalog.Meta.OwnerChecked!.SelectMany(c => c.Ids).ToList();
        Assert.Equal(16, checkedIds.Distinct().Count());
        Assert.All(checkedIds, id => Assert.True(ById[id].AnswerCertain, id));
        Assert.All(Catalog.Meta.OwnerChecked!, c => Assert.Equal("oet.bamf.de", c.Source));
        Assert.Equal(["16", "16", "16", "16", "16", "16", "16"],
            new[] { "BW-04", "MV-04", "NI-04", "NW-04", "ST-04", "SH-04", "TH-04" }.Select(Answer));
        Assert.Equal(("5", "5", "rot-weiß"), (Answer("MV-03"), Answer("NW-03"), Answer("HB-05")));
        Assert.DoesNotContain(Catalog.Questions, q => q.AnswerCertain == false);   // спорных больше нет
    }

    // Немецкие объяснения — уровень B1 (замечание владельца 05.11.2026): короткие предложения, без номеров вариантов
    [Fact]
    public void German_explanations_use_short_sentences()
    {
        Assert.All(Catalog.Questions, q =>
        {
            foreach (var sentence in System.Text.RegularExpressions.Regex.Split(q.Explanation!.De, @"(?<=[.!?])\s+"))
            {
                var withoutRefs = System.Text.RegularExpressions.Regex.Replace(sentence, @"\([^)]*\)", "");
                Assert.True(System.Text.RegularExpressions.Regex.Matches(withoutRefs, @"\w+").Count <= 22, $"{q.Id}: {sentence}");
            }
            Assert.DoesNotMatch(@"\((?:это )?ответ \d\)", q.Explanation.Ru);
        });
    }

    // Одинаковые по смыслу вопросы каталога должны иметь один и тот же ответ
    [Theory]
    [InlineData("I-107", "I-110", "Jahre")]
    [InlineData("I-105", "I-106", "Sie zählen die Stimmen nach dem Ende der Wahl.")]
    [InlineData("I-257", "I-261", "einem Abendgymnasium.")]
    [InlineData("I-152", "I-155", "1933 bis 1945")]
    [InlineData("I-165", "I-180", "Konrad Adenauer")]
    public void Repeated_questions_have_the_same_answer(string a, string b, string expectedPart)
    {
        Assert.Contains(expectedPart, Answer(a));
        Assert.Equal(Answer(a).TrimEnd('.'), Answer(b).TrimEnd('.'));   // «Konrad Adenauer» / «Konrad Adenauer.»
    }

    // Гербы и карты: в каждой земле — своё описание, ответы земель на одинаковые наборы картинок не совпадают
    [Fact]
    public void State_coats_of_arms_and_maps_are_all_different()
    {
        var coats = EinbuergerungstestCatalog.States.Select(s => ById[$"{s.Code}-01"]).Select(q => q.Images![q.Answer!.Value].Description);
        Assert.Equal(16, coats.Distinct().Count());
        foreach (var group in EinbuergerungstestCatalog.States.Select(s => ById[$"{s.Code}-08"]).GroupBy(q => q.Images![0].Description))
            Assert.Equal(group.Count(), group.Select(q => q.Answer).Distinct().Count());
    }

    private static string Answer(string id) => ById[id].Options[ById[id].Answer!.Value];

    // Шаг 4: объяснения de и ru; нормы — в формате адресов сайта (проверены по базе при записи)
    [Fact]
    public void Explanations_have_both_languages_and_valid_norm_keys()
    {
        var explained = Catalog.Questions.Where(q => q.Explanation is not null).ToList();
        Assert.Equal(Catalog.Questions.Count, explained.Count);                    // все 460 (E9)
        Assert.All(explained, q =>
        {
            Assert.True(q.Explanation!.De.Length > 40 && q.Explanation.Ru.Length > 40, q.Id);
            Assert.NotNull(q.Norms);
            Assert.All(q.Norms!, n => Assert.Matches(@"^[a-z0-9-]+/[0-9]+[a-z]*$", n));
        });
        // Вопросы по каталогу BAMF, зависящие от текущих событий, ссылаются на дату каталога
        Assert.Contains("07.05.2025", ById["I-072"].Explanation!.De);
        Assert.Contains("07.05.2025", ById["I-073"].Explanation!.Ru);
    }

    [Fact]
    public void Meta_names_the_bamf_source()
    {
        Assert.Equal("07.05.2025", Catalog.Meta.BamfStand);
        Assert.Matches("^[0-9a-f]{64}$", Catalog.Meta.BamfSha256);
        Assert.StartsWith("https://www.bamf.de/", Catalog.Meta.BamfUrl);
    }

    // ---------- разбор текста PDF BAMF (ежемесячная проверка) — настоящие страницы PDF ----------

    private static IReadOnlyList<BamfQuestion> Fragment() => BamfCatalogText.Parse(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Learning", "Real", "bamf-katalog-auszug.txt")));

    [Fact]
    public void Parses_tasks_of_real_bamf_pages()
    {
        var parsed = Fragment();
        Assert.Equal(["I-001", "I-002", "I-003", "I-021", "I-022", "I-071", "I-072", "I-073", "I-299", "I-300",
            "BW-01", "BW-02", "TH-01", "TH-02", "TH-08", "TH-09", "TH-10"], parsed.Select(q => q.Id));
        Assert.All(parsed, q => Assert.Equal(4, q.Options.Count));
        var q22 = parsed.Single(q => q.Id == "I-022");
        Assert.Equal(["Monarchie", "Diktatur", "Republik", "Fürstentum"], q22.Options);   // подписи «Bild 3/4» не прилипают
        Assert.Equal(["Bild 1", "Bild 2", "Bild 3", "Bild 4"], parsed.Single(q => q.Id == "I-021").Options);
        Assert.Equal("Türkei", parsed.Single(q => q.Id == "I-300").Options[3]);              // «Teil II» не прилипает
    }

    [Fact]
    public void Real_bamf_pages_match_the_stored_fingerprints()
    {
        var parsed = Fragment();
        var known = Catalog.Meta.BamfFingerprints!;
        Assert.Equal(460, known.Count);
        Assert.All(parsed, q => Assert.Equal(known[q.Id], BamfCatalogText.Fingerprint(q.Question, q.Options)));
    }

    [Fact]
    public void Fingerprints_report_changed_missing_and_new_questions()
    {
        var ours = new List<TestQuestion>
        {
            new("I-072", null, 72, "Wie heißt …?", ["A", "B", "C", "Friedrich Merz"], TestQuestionSource.Bamf),
            new("I-073", null, 73, "Fraktionen …", ["A", "B", "C", "D"], TestQuestionSource.Bamf),
        };
        var known = new Dictionary<string, string>
        {
            ["I-072"] = BamfCatalogText.Fingerprint("Wie heißt …?", ["A", "B", "C", "Friedrich Merz"]),
            ["I-073"] = BamfCatalogText.Fingerprint("Fraktionen …", ["A", "B", "C", "D"]),
        };
        var bamf = new List<BamfQuestion>
        {
            new("I-072", "Wie heißt …?", ["A", "B", "C", "Lars Klingbeil"], null),
            new("I-301", "Neue Frage?", ["A", "B", "C", "D"], null),
        };
        Assert.Equal(
            [new CatalogDifference("I-072", "geändert", "Wie heißt …? — A / B / C / Friedrich Merz", "Wie heißt …? — A / B / C / Lars Klingbeil"),
             new CatalogDifference("I-073", "fehlt", "Fraktionen …", null),
             new CatalogDifference("I-301", "neu", null, "Neue Frage? — A / B / C / D")],
            BamfCatalogText.CompareFingerprints(ours, known, bamf));
        // Косметика (кавычки, пробелы у «/») отпечаток не меняет
        Assert.Equal(BamfCatalogText.Fingerprint("A / B „x“", ["1"]), BamfCatalogText.Fingerprint("A/B \"x\"", ["1"]));
    }

    [Theory]
    [InlineData("Wer wählt den Bundeskanzler / die Bundeskanzlerin?", "Wer wählt den Bundeskanzler/die Bundeskanzlerin?")]
    [InlineData("„Stolpersteine“ …", "\"Stolpersteine\" ...")]
    [InlineData("Bild 2", "2")]
    public void Normalize_ignores_typography(string a, string b) =>
        Assert.Equal(BamfCatalogText.Normalize(a), BamfCatalogText.Normalize(b));
}

/// <summary>
/// Шаг d выходных 07.11.2026: каждая ссылка пояснений теста («gg/20») — действующая норма в базе (раньше проверялся только
/// формат; сверка по базе была при записи). Нужна база.
/// </summary>
public class EinbuergerungstestNormsDbTests(Xunit.Abstractions.ITestOutputHelper output)
{
    [GesetzPortal.Tests.Translation.DbFact]
    public async Task Every_explanation_norm_exists_in_the_database()
    {
        var connection = Environment.GetEnvironmentVariable("GESETZPORTAL_DB")
            ?? "Host=localhost;Port=5432;Database=gesetzportal;Username=gesetzportal;Password=dev_password_change_me";
        await using var db = new GesetzPortal.Infrastructure.Persistence.GesetzPortalDbContext(
            new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<GesetzPortal.Infrastructure.Persistence.GesetzPortalDbContext>()
                .UseNpgsql(connection, o => o.UseVector()).Options);
        var refs = EinbuergerungstestCatalog.Load().Questions.SelectMany(q => q.Norms ?? []).Distinct().ToList();
        var missing = new List<string>();
        foreach (var r in refs)
        {
            var (law, number) = (r.Split('/')[0], r.Split('/')[1]);
            var exists = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(db.Norms,
                n => n.Law.Slug == law && n.Number == number && n.Versions.Any(v => v.ValidTo == null && !v.IsRepealed));
            if (!exists) missing.Add(r);
        }
        output.WriteLine($"ссылок {refs.Count}, нет в базе: {string.Join(", ", missing)}");
        Assert.Empty(missing);
    }
}
