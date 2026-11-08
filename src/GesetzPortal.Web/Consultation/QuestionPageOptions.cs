namespace GesetzPortal.Web.Consultation;

/// <summary>
/// Страница консультации «Frage zum Bundesrecht» (/{язык}/frage, решение C11). Секция "QuestionPage".
/// На запущенном сайте выключена (appsettings.Production.json) до решений по модели (Q1) и юристу (Q8).
/// </summary>
public sealed class QuestionPageOptions
{
    public const string Section = "QuestionPage";

    /// <summary>По умолчанию выключено; включено только в appsettings.Development.json (проверка безопасности 08.11.2026).</summary>
    public bool Enabled { get; set; }

    /// <summary>Сколько вопросов с одного адреса за <see cref="Window"/> (решение владельца: 5 за 10 минут — для разработки).</summary>
    public int MaxQuestions { get; set; } = 5;

    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Длина вопроса, знаков.</summary>
    public int MaxQuestionLength { get; set; } = 1000;
}
