using GesetzPortal.Ai;
using GesetzPortal.Ai.Consultation;

namespace GesetzPortal.Tests.Consultation;

/// <summary>
/// Запасная модель и дневной предел расходов консультации (шаг f выходных 07.11.2026) — на поддельных моделях, без
/// платного API.
/// </summary>
public class ModelSafeguardsTests
{
    private sealed class FakeModel(string name, Func<ChatReply> answer) : IChatModel
    {
        public int Calls { get; private set; }
        public string Name => name;

        public Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(answer());
        }
    }

    private static ChatReply Reply(string text, string? stop = "end_turn", int input = 1000, int output = 500) =>
        new(text, input, output, TimeSpan.FromSeconds(1), stop);

    [Fact]
    public async Task Refusal_goes_to_the_fallback_model_once()
    {
        var primary = new FakeModel("anthropic:claude-opus-5-5", () => Reply("", "refusal"));
        var fallback = new FakeModel("anthropic:claude-sonnet-5-5", () => Reply("Antwort"));
        var reply = await new FallbackChatModel(primary, fallback).CompleteAsync("s", "u", default);
        Assert.Equal("Antwort", reply.Text);
        Assert.Equal("anthropic:claude-sonnet-5-5", reply.AnsweredBy);
        Assert.Equal(2000, reply.InputTokens);   // токены отказа тоже оплачены
        Assert.Equal((1, 1), (primary.Calls, fallback.Calls));
    }

    [Fact]
    public async Task Normal_answer_does_not_touch_the_fallback()
    {
        var fallback = new FakeModel("b", () => Reply("nein"));
        var reply = await new FallbackChatModel(new FakeModel("a", () => Reply("ja")), fallback).CompleteAsync("s", "u", default);
        Assert.Equal("ja", reply.Text);
        Assert.Null(reply.AnsweredBy);
        Assert.Equal(0, fallback.Calls);
    }

    [Fact]
    public async Task Transient_failure_goes_to_the_fallback_permanent_does_not()
    {
        var overloaded = new FakeModel("a", () => throw new ChatModelUnavailableException("529", transient: true));
        var reply = await new FallbackChatModel(overloaded, new FakeModel("b", () => Reply("ok"))).CompleteAsync("s", "u", default);
        Assert.Equal("b", reply.AnsweredBy);

        var badKey = new FakeModel("a", () => throw new ChatModelUnavailableException("401", transient: false));
        var fallback = new FakeModel("b", () => Reply("ok"));
        await Assert.ThrowsAsync<ChatModelUnavailableException>(() => new FallbackChatModel(badKey, fallback).CompleteAsync("s", "u", default));
        Assert.Equal(0, fallback.Calls);
    }

    [Fact]
    public void User_cancellation_is_not_a_reason_for_the_fallback()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.False(FallbackChatModel.IsTransient(new OperationCanceledException(), cancelled.Token));
        Assert.True(FallbackChatModel.IsTransient(new TaskCanceledException(), CancellationToken.None)); // таймаут HttpClient
        Assert.True(FallbackChatModel.IsTransient(new HttpRequestException(), CancellationToken.None));
        Assert.False(FallbackChatModel.IsTransient(new ConsultationBudgetExceededException(2, 2), CancellationToken.None));
    }

    [Fact]
    public void Prices_follow_the_documentation_and_unknown_models_are_charged_high()
    {
        Assert.Equal((4m, 20m), ModelPrices.For("anthropic:claude-opus-5-5"));
        Assert.Equal((2m, 10m), ModelPrices.For("anthropic:claude-sonnet-5-5"));
        Assert.Equal((0m, 0m), ModelPrices.For("ollama:gemma4:12b"));
        Assert.Equal((10m, 50m), ModelPrices.For("anthropic:claude-unknown"));
        // 10 000 входных + 2 000 выходных токенов у Opus 5.5: 0,04 + 0,04 = $0,08 — как в оценке плана ($0,08–0,12 за ответ)
        Assert.Equal(0.08m, ModelPrices.Cost(Reply("", input: 10_000, output: 2_000), ModelPrices.For("anthropic:claude-opus-5-5")));
    }

    [Fact]
    public async Task Daily_budget_stops_calls_and_resets_after_midnight_in_Berlin()
    {
        var now = new DateTimeOffset(2026, 11, 7, 22, 30, 0, TimeSpan.Zero); // 23:30 в Берлине
        var budget = new ConsultationBudget(0.10m, () => now);
        var model = new BudgetedChatModel(new FakeModel("anthropic:claude-opus-5-5", () => Reply("x", input: 10_000, output: 2_000)),
            budget, ModelPrices.For("anthropic:claude-opus-5-5"));

        await model.CompleteAsync("s", "u", default);                 // $0,08
        await model.CompleteAsync("s", "u", default);                 // $0,16 — предел превышен уже после ответа
        await Assert.ThrowsAsync<ConsultationBudgetExceededException>(() => model.CompleteAsync("s", "u", default));
        Assert.Equal(0.16m, budget.SpentToday);

        now = now.AddHours(1);                                        // 00:30 в Берлине — новый день
        Assert.Equal(0m, budget.SpentToday);
        await model.CompleteAsync("s", "u", default);
    }

    [Fact]
    public async Task Site_model_shares_one_budget_between_primary_and_fallback()
    {
        var options = new ConsultationOptions
        {
            Provider = "Anthropic", Model = "claude-opus-5-5", FallbackModel = "claude-sonnet-5-5", DailyBudgetUsd = 1m,
        };
        var budget = new ConsultationBudget(options.DailyBudgetUsd);
        var model = DependencyInjection.CreateConsultationModel(options, budget: budget,
            create: o => o.Model == "claude-opus-5-5"
                ? new FakeModel("anthropic:claude-opus-5-5", () => Reply("", "refusal", input: 10_000, output: 0))
                : new FakeModel("anthropic:claude-sonnet-5-5", () => Reply("Antwort", input: 10_000, output: 2_000)));

        var reply = await model.CompleteAsync("s", "u", default);
        Assert.Equal("anthropic:claude-sonnet-5-5", reply.AnsweredBy);
        // Отказ Opus: 10 000 × $4 = $0,04; ответ Sonnet: 10 000 × $2 + 2 000 × $10 = $0,04
        Assert.Equal(0.08m, budget.SpentToday);
    }

    [Fact]
    public void Without_fallback_model_the_site_uses_only_the_primary()
    {
        var model = DependencyInjection.CreateConsultationModel(new ConsultationOptions { Provider = "Ollama", Model = "gemma4:12b" },
            create: o => new FakeModel($"ollama:{o.Model}", () => Reply("x")));
        Assert.IsType<BudgetedChatModel>(model);
        Assert.Equal("ollama:gemma4:12b", model.Name);
    }
}
