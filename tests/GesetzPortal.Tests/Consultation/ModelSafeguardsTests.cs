using GesetzPortal.Ai;
using GesetzPortal.Ai.Consultation;

namespace GesetzPortal.Tests.Consultation;

/// <summary>
/// Только основная модель (без запасной, C14) и дневной предел расходов консультации (шаг f выходных 07.11.2026) — на поддельных моделях, без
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
    public async Task Refusal_of_Opus_is_not_sent_to_another_model()
    {
        // Решение владельца 08.11.2026 (C14): запасной модели нет — отказ остаётся отказом (страница: честный отказ, ответ
        // из пакета возвращается), Sonnet не вызывается
        var calls = new List<string>();
        var options = new ConsultationOptions { Provider = "Anthropic", Model = "claude-opus-5-5", DailyBudgetUsd = 1m };
        var budget = new ConsultationBudget(options.DailyBudgetUsd);
        var model = DependencyInjection.CreateConsultationModel(options, budget: budget, create: o =>
        {
            calls.Add(o.Model);
            return new FakeModel($"anthropic:{o.Model}", () => Reply("", "refusal", input: 10_000, output: 0));
        });

        var reply = await model.CompleteAsync("s", "u", default);
        Assert.Equal("refusal", reply.StopReason);
        Assert.Equal(["claude-opus-5-5"], calls);
        Assert.Equal(0.04m, budget.SpentToday); // отказ тоже оплачен: 10 000 × $4 за 1 млн
    }

    [Fact]
    public async Task Unavailable_Opus_is_reported_not_replaced()
    {
        var model = DependencyInjection.CreateConsultationModel(
            new ConsultationOptions { Provider = "Anthropic", Model = "claude-opus-5-5", DailyBudgetUsd = 1m },
            create: o => new FakeModel($"anthropic:{o.Model}", () => throw new ChatModelUnavailableException("529", transient: true)));
        await Assert.ThrowsAsync<ChatModelUnavailableException>(() => model.CompleteAsync("s", "u", default));
    }

    [Fact]
    public void Site_uses_only_the_primary_model()
    {
        var model = DependencyInjection.CreateConsultationModel(new ConsultationOptions { Provider = "Ollama", Model = "gemma4:12b" },
            create: o => new FakeModel($"ollama:{o.Model}", () => Reply("x")));
        Assert.IsType<BudgetedChatModel>(model);
        Assert.Equal("ollama:gemma4:12b", model.Name);
    }
}
