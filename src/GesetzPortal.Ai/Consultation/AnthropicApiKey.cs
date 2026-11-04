namespace GesetzPortal.Ai.Consultation;

/// <summary>
/// Ключ API Anthropic — только из переменной окружения <see cref="Variable"/> (решение владельца 04.11.2026, D35):
/// стандартную ANTHROPIC_API_KEY программа не читает, чтобы Claude Code на этом компьютере работал по подписке, а не
/// списывал с API-счёта. Значение ключа нигде не выводится (ни в журнал, ни в ошибки).
/// </summary>
public static class AnthropicApiKey
{
    public const string Variable = "GESETZPORTAL_ANTHROPIC_API_KEY";

    /// <summary>Ключ или null, если переменная не задана.</summary>
    public static string? Read() =>
        Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } key ? key.Trim() : null;

    /// <summary>Ключ; нет — понятная ошибка без значения.</summary>
    public static string Require() => Read()
        ?? throw new InvalidOperationException($"Ключ API Anthropic не задан: переменная окружения {Variable} пуста.");
}
