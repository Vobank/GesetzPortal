using GesetzPortal.Ai.Consultation;

/// <summary>
/// Счётчик стоимости платного API для замеров (решение владельца 07.11.2026: предел $1 на замер «потолка»). Цены Claude Haiku
/// 5.5 — $0,10 / $0,50 за 1 млн входных / выходных токенов. При превышении предела — исключение, запросов больше нет.
/// </summary>
sealed class CostLimitedChatModel(IChatModel inner, decimal limitUsd = 1.00m, decimal inputPerMillion = 0.10m, decimal outputPerMillion = 0.50m) : IChatModel
{
    private static readonly object Gate = new();
    public static long InputTokens { get; private set; }
    public static long OutputTokens { get; private set; }
    public static int Calls { get; private set; }
    public static decimal SpentUsd(decimal inPerM = 0.10m, decimal outPerM = 0.50m) => InputTokens * inPerM / 1_000_000m + OutputTokens * outPerM / 1_000_000m;

    public string Name => inner.Name;

    public async Task<ChatReply> CompleteAsync(string system, string user, CancellationToken ct)
    {
        lock (Gate)
            if (SpentUsd(inputPerMillion, outputPerMillion) >= limitUsd)
                throw new InvalidOperationException($"Предел расходов на замер ${limitUsd} достигнут — запрос не отправлен.");
        var reply = await inner.CompleteAsync(system, user, ct);
        lock (Gate)
        {
            InputTokens += reply.InputTokens ?? 0;
            OutputTokens += reply.OutputTokens ?? 0;
            Calls++;
        }
        return reply;
    }
}
