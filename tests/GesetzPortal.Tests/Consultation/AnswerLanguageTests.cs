using GesetzPortal.Ai.Consultation;

namespace GesetzPortal.Tests.Consultation;

public class AnswerLanguageTests
{
    // Вопросы из пробы консультации (docs/eval/consultation-2026-11-01)
    [Theory]
    [InlineData("Wer ist Kaufmann im Sinne des Handelsgesetzbuchs?", "de")]
    [InlineData("Darf ich die Miete mindern, wenn die Wohnung einen Mangel hat?", "de")]
    [InlineData("What is the punishment for murder?", "en")]
    [InlineData("Who is recognised as a refugee in Germany?", "en")]
    [InlineData("Какая минимальная продолжительность ежегодного отпуска у работника?", "ru")]
    [InlineData("Как оформить развод в Австрии?", "ru")]
    [InlineData("Хто має право на базове забезпечення для шукачів роботи?", "uk")]
    [InlineData("Яке покарання за крадіжку?", "uk")]
    [InlineData("Hırsızlığın cezası nedir?", "tr")]
    [InlineData("Almanya'da otoyolda hız sınırı var mı?", "tr")]
    public void Detects_question_language(string question, string expected) =>
        Assert.Equal(expected, AnswerLanguage.DetectQuestion(question));

    // Начала настоящих ответов: Sonnet ответил по-немецки на английский вопрос (en-1), gemma — по-английски на турецкий (nb-4)
    [Fact]
    public void German_answer_to_english_question_is_wrong()
    {
        const string answer = """
            STATUS: ANSWER
            Für den Mieter beträgt die ordentliche Kündigungsfrist bei Wohnraum grundsätzlich drei Monate: Die Kündigung muss
            spätestens am dritten Werktag eines Kalendermonats zum Ablauf des übernächsten Monats erfolgen.
            Die Verlängerung der Frist nach fünf und acht Jahren betrifft nach § 573c Abs. 1 Satz 2 BGB nur den Vermieter.
            """;
        Assert.Equal("de", AnswerLanguage.DetectAnswer(answer));
        Assert.True(AnswerLanguage.IsWrong(answer, "en"));
    }

    [Fact]
    public void English_refusal_to_turkish_question_is_wrong()
    {
        const string answer = """
            STATUS: NO_BASIS
            I cannot answer this question on the basis of the available provisions, as the provided texts do not contain
            information regarding general speed limits on German roads.
            """;
        Assert.True(AnswerLanguage.IsWrong(answer, "tr"));
    }

    // Немецкие цитаты, термины в скобках и строка «Normen:» не делают русский ответ немецким
    [Fact]
    public void German_quotes_do_not_count()
    {
        const string answer = """
            STATUS: ANSWER
            Минимальный ежегодный отпуск составляет не менее 24 рабочих дней (Werktage) в год (§ 3 Abs. 1 BUrlG).
            Закон гласит: «Der Urlaub beträgt jährlich mindestens 24 Werktage». Также: „Als Werktage gelten alle Kalendertage,
            die nicht Sonn- oder gesetzliche Feiertage sind.“
            Normen: § 1 BUrlG, § 3 Abs. 1 BUrlG
            """;
        Assert.Equal("ru", AnswerLanguage.DetectAnswer(answer));
        Assert.False(AnswerLanguage.IsWrong(answer, "ru"));
    }

    [Fact]
    public void English_answer_with_german_quotes_is_english()
    {
        const string answer = """
            STATUS: ANSWER
            Under German federal law, murder (Mord) is punished with life imprisonment (lebenslange Freiheitsstrafe).
            § 211 Abs. 1 StGB states: „Der Mörder wird mit lebenslanger Freiheitsstrafe bestraft.“ Whether a killing counts
            as murder depends on specific characteristics listed in the law.
            """;
        Assert.False(AnswerLanguage.IsWrong(answer, "en"));
    }

    [Fact]
    public void Unknown_language_is_not_wrong()
    {
        Assert.False(AnswerLanguage.IsWrong("STATUS: ANSWER\n§ 573 BGB.", "en"));
        Assert.False(AnswerLanguage.IsWrong("Der Vermieter kann kündigen, wenn er ein berechtigtes Interesse hat.", null));
    }
}

public class ConsultationLimitsTests
{
    [Fact]
    public void Short_norms_stay_whole()
    {
        Assert.Equal([1000, 5000, 12000], ConsultationService.CharLimits([1000, 5000, 20000], 12000, 45000));
    }

    [Fact]
    public void Long_norms_are_shortened_evenly_when_total_is_exceeded()
    {
        var limits = ConsultationService.CharLimits([2000, 12000, 12000, 12000, 12000, 3000], 12000, 45000);
        Assert.Equal(2000, limits[0]);
        Assert.Equal(3000, limits[5]);
        Assert.All(limits.Skip(1).Take(4), l => Assert.Equal(10000, l));
        Assert.True(limits.Sum() <= 45000);
    }
}

public class LanguageRetryTests
{
    private sealed class FakeModel(params string[] replies) : IChatModel
    {
        public List<string> Users { get; } = [];
        public string Name => "fake";

        public Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
        {
            Users.Add(user);
            return Task.FromResult(new ChatReply(replies[Users.Count - 1], 100, 50, TimeSpan.FromSeconds(2), "stop"));
        }
    }

    private static readonly ConsultationContext Context = new("What is the notice period?", [], ConsultationPrompt.System, "<question>…</question>");

    private const string German = "STATUS: ANSWER\nDie Kündigung ist spätestens am dritten Werktag eines Kalendermonats zum Ablauf des übernächsten Monats zulässig, und die Frist für den Mieter verlängert sich nicht.";
    private const string English = "STATUS: ANSWER\nThe tenant must give notice by the third working day of a month, and the lease ends at the end of the month after next; this is not extended for the tenant.";

    [Fact]
    public async Task Wrong_language_is_asked_again_with_reminder()
    {
        var model = new FakeModel(German, English);
        var result = await ConsultationService.CompleteAsync(model, Context, "en", retryWrongLanguage: true, CancellationToken.None);
        var reply = result.Reply;

        Assert.True(result.Retried);
        Assert.Equal(German, result.FirstAttempt!.Text);
        Assert.Equal(English, reply.Text);
        Assert.Equal(2, model.Users.Count);
        Assert.Contains("written in English", model.Users[1]);
        Assert.Equal(TimeSpan.FromSeconds(4), reply.Duration);
        Assert.Equal(200, reply.InputTokens);
    }

    [Fact]
    public async Task Right_language_is_not_asked_again()
    {
        var model = new FakeModel(English);
        var result = await ConsultationService.CompleteAsync(model, Context, "en", retryWrongLanguage: true, CancellationToken.None);
        Assert.False(result.Retried);
        Assert.Single(model.Users);
    }

    [Fact]
    public async Task Retry_can_be_switched_off()
    {
        var model = new FakeModel(German);
        var result = await ConsultationService.CompleteAsync(model, Context, "en", retryWrongLanguage: false, CancellationToken.None);
        Assert.False(result.Retried);
    }
}

public class OllamaThinkTests
{
    [Theory]
    [InlineData("false", false)]
    [InlineData("", false)]
    [InlineData("true", true)]
    public void Boolean_think_values(string think, bool expected) =>
        Assert.Equal(expected, OllamaChatModel.ThinkValue(think));

    // gpt-oss: рассуждение не отключается, передаётся уровень
    [Fact]
    public void Gpt_oss_levels_stay_strings() => Assert.Equal("medium", OllamaChatModel.ThinkValue(" Medium "));
}

public class MixedLanguageTests
{
    // gpt-oss, tr-2: первая фраза на турецком, объяснение по-немецки
    [Fact]
    public void Turkish_start_with_german_explanation_is_wrong()
    {
        const string answer = """
            STATUS: ANSWER
            Bir işçinin yıllık izni en az 24 iş günüdür.

            **Begründung**
            Nach § 3 BUrlG beträgt der Urlaub jährlich mindestens 24 Werktage. Werktage sind laut § 3 BUrlG alle Kalendertage,
            die weder Sonn- noch gesetzliche Feiertage sind. Damit ist die Mindestanzahl der Urlaubstage für einen Arbeitnehmer festgelegt.
            """;
        Assert.True(AnswerLanguage.IsWrong(answer, "tr"));
    }

    // Короткий украинский абзац без «і/ї/є» не должен считаться русским
    [Fact]
    public void Short_ukrainian_paragraph_without_marks_is_not_russian()
    {
        const string answer = """
            STATUS: ANSWER
            Орендар може розірвати договір не пізніше третього робочого дня місяця; це приблизно три місяці.

            - Подовження строку лише для орендодавця: „Die Kündigungsfrist für den Vermieter verlängert sich…“ Тому для орендаря строк залишається таким самим, як завжди, без змін.
            """;
        Assert.False(AnswerLanguage.IsWrong(answer, "uk"));
    }
}
