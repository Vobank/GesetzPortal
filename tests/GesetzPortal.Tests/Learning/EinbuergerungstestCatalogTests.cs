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
        Assert.InRange(Catalog.Questions.Count(q => q.Source == TestQuestionSource.Bamf), 100, 160);
    }

    [Fact]
    public void Brandenburg_numbering_error_of_annex_is_fixed() =>
        Assert.Equal(("Welches ist ein Landkreis in Brandenburg?", "Für wie viele Jahre wird der Landtag in Brandenburg gewählt?"),
            (ById["BB-02"].Question, ById["BB-03"].Question));

    // Картинки до ответа юриста не показываем — у каждой есть описание BAMF; у вариантов «Bild 1–4» — по описанию на вариант
    // или одно описание с пунктами 1.–4. (карты, бюллетень)
    [Fact]
    public void Every_picture_question_has_bamf_descriptions()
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
    public void Real_bamf_pages_match_the_catalog()
    {
        var parsed = Fragment();
        var ours = Catalog.Questions.Where(q => parsed.Any(p => p.Id == q.Id)).ToList();
        Assert.Empty(BamfCatalogText.Compare(ours, parsed));
    }

    [Fact]
    public void Compare_reports_changed_answer_missing_and_new_questions()
    {
        var ours = new List<TestQuestion>
        {
            new("I-072", null, 72, "Wie heißt …?", ["A", "B", "C", "Olaf Scholz"], TestQuestionSource.Bamf),
            new("I-073", null, 73, "Fraktionen …", ["A", "B", "C", "D"], TestQuestionSource.Bamf),
        };
        var bamf = new List<BamfQuestion>
        {
            new("I-072", "Wie heißt …?", ["A", "B", "C", "Friedrich Merz"], null),
            new("I-301", "Neue Frage?", ["A", "B", "C", "D"], null),
        };
        Assert.Equal(
            [new CatalogDifference("I-072", "Antwort 4", "Olaf Scholz", "Friedrich Merz"),
             new CatalogDifference("I-073", "fehlt", "Fraktionen …", null),
             new CatalogDifference("I-301", "neu", null, "Neue Frage?")],
            BamfCatalogText.Compare(ours, bamf));
    }

    [Theory]
    [InlineData("Wer wählt den Bundeskanzler / die Bundeskanzlerin?", "Wer wählt den Bundeskanzler/die Bundeskanzlerin?")]
    [InlineData("„Stolpersteine“ …", "\"Stolpersteine\" ...")]
    [InlineData("Bild 2", "2")]
    public void Normalize_ignores_typography(string a, string b) =>
        Assert.Equal(BamfCatalogText.Normalize(a), BamfCatalogText.Normalize(b));
}
