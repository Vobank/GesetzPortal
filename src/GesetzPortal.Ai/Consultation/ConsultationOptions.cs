namespace GesetzPortal.Ai.Consultation;

/// <summary>
/// Настройки консультации, секция "Consultation". Модель меняется настройкой (решение C1):
/// <list type="bullet">
/// <item><c>Provider = "Ollama"</c> — открытая модель локально (бесплатно), <c>Model</c> — имя в Ollama;</item>
/// <item><c>Provider = "Anthropic"</c> — Claude через платный API. Ключ — только в переменной окружения
///   ANTHROPIC_API_KEY или user-secrets, не в репозитории; включать только с согласия владельца.</item>
/// </list>
/// </summary>
public sealed class ConsultationOptions
{
    public const string Section = "Consultation";

    public string Provider { get; set; } = "Ollama";

    public string Model { get; set; } = "gemma4:12b";

    /// <summary>Адрес Ollama (для Provider = "Ollama").</summary>
    public string Endpoint { get; set; } = "http://127.0.0.1:11434";

    /// <summary>Сколько норм из поиска показывать модели.</summary>
    public int ContextNorms { get; set; } = 6;

    /// <summary>Длинные нормы обрезаются: таблицы и приложения иначе займут весь контекст.</summary>
    public int MaxCharsPerNorm { get; set; } = 4000;

    /// <summary>Размер контекста модели в Ollama (num_ctx): инструкции + нормы + вопрос + ответ.</summary>
    public int ContextTokens { get; set; } = 16384;

    public int MaxAnswerTokens { get; set; } = 2000;

    /// <summary>Для Ollama: низкая — меньше «фантазии».</summary>
    public double Temperature { get; set; } = 0.2;

    /// <summary>Для Anthropic: глубина рассуждения (low, medium, high).</summary>
    public string Effort { get; set; } = "medium";
}
