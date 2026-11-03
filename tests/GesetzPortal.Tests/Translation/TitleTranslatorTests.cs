using GesetzPortal.Ai.Consultation;
using GesetzPortal.Ai.Translation;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure.Reading;

namespace GesetzPortal.Tests.Translation;

/// <summary>Перевод заголовков (Q22): разбор ответа модели, проверка переводов программой, предел стоимости.</summary>
public class TitleTranslatorTests
{
    private static readonly Language Ru = SupportedLanguages.All.Single(l => l.Code == "ru");

    /// <summary>Поддельная модель: отвечает переводом «[ru] …» на каждую строку и считает токены.</summary>
    private sealed class FakeModel(Func<string, string>? translate = null, Exception? fail = null) : IChatModel
    {
        public int Calls;
        public string Name => "fake";

        public Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            if (fail is not null) throw fail;
            var lines = user.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l =>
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
        var model = new FakeModel(fail: new InvalidOperationException("ANTHROPIC_API_KEY не задан"));
        var run = await Translator(model).TranslateAsync([new("Kaution", "BGB")], Ru, CancellationToken.None);
        Assert.Empty(run.Translations);
        Assert.Contains("ANTHROPIC_API_KEY", run.Error);
    }

    [Fact]
    public void Same_text_with_different_spaces_has_one_key() =>
        Assert.Equal(TitleTranslations.Hash("Ordentliche  Kündigung "), TitleTranslations.Hash("Ordentliche Kündigung"));
}
