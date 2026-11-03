using GesetzPortal.Ai.Consultation;
using GesetzPortal.Ai.Search;
using GesetzPortal.Infrastructure.Search;
using Microsoft.Extensions.Logging.Abstractions;

namespace GesetzPortal.Tests.Search;

public class QueryRewriteTests
{
    [Theory]
    [InlineData("Kündigung Eigenbedarf Vermieter Freund Wohnung Räumung", "Kündigung Eigenbedarf Vermieter Freund Wohnung Räumung")]
    [InlineData("**Suchanfrage:** Rückzahlung Mietkaution Wohnung\n\nErklärung: …", "Rückzahlung Mietkaution Wohnung")]
    [InlineData("\"Widerspruch Verwaltungsakt Frist\"", "Widerspruch Verwaltungsakt Frist")]
    // Номера норм убираются: выдуманная ссылка сработала бы в поиске как прямая
    [InlineData("Kündigung § 573 Abs. 2 BGB Eigenbedarf", "Kündigung BGB Eigenbedarf")]
    [InlineData("Art. 16a GG Asyl", "GG Asyl")]
    // Настоящие ответы Claude Haiku: вступление или повтор вопроса, запрос — ниже
    [InlineData("Ich verstehe, dass Sie Hilfe brauchen. Hier ist der Suchbegriff:\n\nGeschwindigkeitsüberschreitung Bußgeldbescheid Einspruch",
        "Geschwindigkeitsüberschreitung Bußgeldbescheid Einspruch")]
    [InlineData("Alman vatandaşlığına geçmenin şartları nelerdir?\n\n\n<reasoning>Turkish question.</reasoning>\nEinbürgerung Voraussetzungen",
        "Einbürgerung Voraussetzungen")]
    [InlineData("Wer Anspruch hat, hängt vom Aufenthaltsstatus ab.\n\nSuchanfrage: Sozialleistung Anspruchsberechtigte Ausländer",
        "Sozialleistung Anspruchsberechtigte Ausländer")]
    [InlineData("Пошуковий запит: Aufenthaltserlaubnis vorübergehender Schutz", "Aufenthaltserlaubnis vorübergehender Schutz")]
    [InlineData("Бажаний пошуковий запит:\n\nEinbürgerung Voraussetzungen Staatsangehörigkeitsgesetz", "Einbürgerung Voraussetzungen Staatsangehörigkeitsgesetz")]
    public void Cleans_model_reply(string reply, string expected) => Assert.Equal(expected, QueryRewritePrompt.Clean(reply));

    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("§ 573")]
    public void Unusable_reply_is_null(string reply) => Assert.Null(QueryRewritePrompt.Clean(reply));

    [Fact]
    public void Long_reply_is_cut_at_word()
    {
        var reply = string.Join(" ", Enumerable.Repeat("Mietsicherheit", 40));
        var clean = QueryRewritePrompt.Clean(reply)!;
        Assert.True(clean.Length <= QueryRewritePrompt.MaxLength);
        Assert.EndsWith("Mietsicherheit", clean);
    }

    [Theory]
    [InlineData("Смотри, хозяин хочет меня выселить", true)]
    [InlineData("Kaution", false)]                         // одно слово — человек уже назвал термин
    [InlineData("§ 573 BGB", false)]                       // прямая ссылка
    [InlineData("Was regelt § 573 BGB?", false)]
    public void Rewrites_only_free_text(string query, bool expected) => Assert.Equal(expected, LawSearch.ShouldRewrite(query));

    private sealed class FakeModel(Func<string, string> answer) : IChatModel
    {
        public int Calls;
        public string Name => "fake";

        public Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new ChatReply(answer(user), null, null, TimeSpan.Zero, "stop"));
        }
    }

    private static QueryRewriter Rewriter(FakeModel first, FakeModel retry) =>
        new(new QueryRewriteOptions { Provider = "Ollama" }, NullLogger<QueryRewriter>.Instance, t => t == 0 ? first : retry);

    [Fact]
    public async Task Rewrites_and_caches()
    {
        var model = new FakeModel(_ => "Mietsicherheit Rückzahlung");
        var rewriter = Rewriter(model, new FakeModel(_ => throw new InvalidOperationException()));
        Assert.Equal("Mietsicherheit Rückzahlung", (await rewriter.RewriteAsync("не вернули залог", CancellationToken.None))?.Query);
        Assert.Equal("Mietsicherheit Rückzahlung", (await rewriter.RewriteAsync("не вернули залог", CancellationToken.None))?.Query);
        Assert.Equal(1, model.Calls);
    }

    [Fact]
    public async Task Failure_falls_back_to_retry_then_to_null()
    {
        // Первая попытка — сбой (gemma зациклилась, Ollama ответила 500), вторая — с небольшой случайностью
        var failing = new FakeModel(_ => throw new HttpRequestException("token repeat limit reached"));
        var retry = new FakeModel(_ => "Aufenthaltserlaubnis Verlängerung vorübergehender Schutz");
        Assert.Equal("Aufenthaltserlaubnis Verlängerung vorübergehender Schutz",
            (await Rewriter(failing, retry).RewriteAsync("продлить вид на жительство", CancellationToken.None))?.Query);

        // Обе попытки не удались — null: поиск идёт только по исходному вопросу
        var empty = new FakeModel(_ => "");
        Assert.Null(await Rewriter(failing, empty).RewriteAsync("продлить вид на жительство", CancellationToken.None));
    }

    /// <summary>Признак «правовой вопрос» — отдельной строкой (решение владельца 03.11.2026), не по фразе в запросе.</summary>
    [Theory]
    [InlineData("LEGAL: yes\nQUERY: Kündigung Eigenbedarf Vermieter", true, "Kündigung Eigenbedarf Vermieter")]
    [InlineData("**LEGAL:** yes\n**QUERY:** Mietsicherheit Rückzahlung", true, "Mietsicherheit Rückzahlung")]
    [InlineData("LEGAL: no\nQUERY:", false, null)]
    [InlineData("LEGAL: No\nQUERY: Kochrezept", false, null)]
    [InlineData("Mietsicherheit Rückzahlung", true, "Mietsicherheit Rückzahlung")]   // без строки LEGAL — правовой
    [InlineData("LEGAL: yes\nQUERY: keine rechtliche Fragestellung", true, "keine rechtliche Fragestellung")]   // фразу больше не узнаём
    public void Legal_flag_is_a_separate_field(string reply, bool legal, string? query)
    {
        var parsed = QueryRewritePrompt.Parse(reply)!;
        Assert.Equal(legal, parsed.IsLegal);
        Assert.Equal(query, parsed.Query);
    }

    [Fact]
    public void Legal_yes_without_query_is_unusable() => Assert.Null(QueryRewritePrompt.Parse("LEGAL: yes\nQUERY:"));

    [Theory]
    [InlineData("Short", QueryRewritePrompt.Short)]
    [InlineData("short", QueryRewritePrompt.Short)]
    [InlineData("Default", QueryRewritePrompt.System)]
    [InlineData(null, QueryRewritePrompt.System)]
    public void Prompt_by_setting(string? name, string expected) => Assert.Equal(expected, QueryRewritePrompt.For(name));

    [Fact]
    public async Task Short_prompt_is_sent_to_model()
    {
        string? system = null;
        var model = new RecordingModel(s => system = s);
        var rewriter = new QueryRewriter(new QueryRewriteOptions { Provider = "Ollama", Prompt = "Short" }, NullLogger<QueryRewriter>.Instance, _ => model);
        await rewriter.RewriteAsync("не вернули залог", CancellationToken.None);
        Assert.Equal(QueryRewritePrompt.Short, system);
    }

    private sealed class RecordingModel(Action<string> onSystem) : IChatModel
    {
        public string Name => "recording";

        public Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
        {
            onSystem(system);
            return Task.FromResult(new ChatReply("Mietsicherheit Rückzahlung", null, null, TimeSpan.Zero, "stop"));
        }
    }

    [Fact]
    public async Task Off_does_not_call_model()
    {
        var model = new FakeModel(_ => "x y z");
        var rewriter = new QueryRewriter(new QueryRewriteOptions { Provider = "Off" }, NullLogger<QueryRewriter>.Instance, _ => model);
        Assert.Null(await rewriter.RewriteAsync("не вернули залог", CancellationToken.None));
        Assert.Equal(0, model.Calls);
    }
}
