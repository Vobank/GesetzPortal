namespace GesetzPortal.Core.Learning;

/// <summary>Откуда текст вопроса (решение владельца 04.11.2026, E2).</summary>
public enum TestQuestionSource
{
    /// <summary>Anlage 1 EinbTestV (gesetze-im-internet.de) — совпадает с каталогом BAMF.</summary>
    Anlage,

    /// <summary>Каталог BAMF (PDF, Stand 07.05.2025) — там, где он расходится с Anlage 1; показывается с пометкой.</summary>
    Bamf,
}

/// <summary>Картинка вопроса, заменённая описанием словами из PDF BAMF (до ответа юриста картинки не показываются, Q24).</summary>
/// <param name="Label">«Bild 1» … «Bild 4» — если картинки и есть варианты ответа; null — одна картинка к вопросу.</param>
public sealed record TestImage(string? Label, string Description);

/// <summary>Текст вопроса и вариантов в версии PDF BAMF — для варианта 2 настройки источника (D43); null — совпадает с основным.</summary>
public sealed record TestQuestionText(string Question, IReadOnlyList<string> Options);

/// <summary>
/// Источник текста каталога (D43, решение владельца по второй предварительной оценке; окончательно — после юриста).
/// </summary>
public enum TestCatalogSource
{
    /// <summary>Вариант 1 (по умолчанию): Anlage 1 EinbTestV (§ 5 Abs. 1 UrhG), из PDF BAMF — только изменившиеся факты (E12).</summary>
    Anlage,

    /// <summary>Вариант 2: версия PDF BAMF, как до E12 (правило E2/E3).</summary>
    Bamf,
}

/// <summary>
/// Вопрос теста «Leben in Deutschland» / Einbürgerungstest (E1, E2): 300 общих (Id «I-001» … «I-300») и по 10 о каждой
/// земле («BY-01» …). Тексты вопроса и вариантов — дословно из источника, не меняются.
/// </summary>
/// <param name="State">Федеральная земля для вопросов части II; null — общий вопрос.</param>
/// <param name="ImageCredit">Подпись к картинке из PDF BAMF («© Bundesregierung/…»).</param>
/// <param name="Answer">Номер верного варианта 0–3 по каталогу BAMF; null — ещё не определён (шаг 3 плана).</param>
/// <param name="AnswerCertain">false — ответ Claude Code не уверен, его проверяет владелец на oet.bamf.de.</param>
/// <param name="Norms">Нормы к объяснению «закон/номер» по адресам сайта («gg/5»); пусто — вопрос о фактах без нормы.</param>
/// <param name="Explanation">Объяснение верного ответа (шаг 4); null — ещё не написано.</param>
public sealed record TestQuestion(
    string Id,
    string? State,
    int Number,
    string Question,
    IReadOnlyList<string> Options,
    TestQuestionSource Source,
    IReadOnlyList<TestImage>? Images = null,
    string? ImageCredit = null,
    int? Answer = null,
    bool? AnswerCertain = null,
    IReadOnlyList<string>? Norms = null,
    TestExplanation? Explanation = null,
    string? Topic = null,
    TestQuestionText? Bamf = null)
{
    public bool IsStateQuestion => State is not null;

    /// <summary>
    /// Вопрос в версии источника: для <see cref="TestCatalogSource.Bamf"/> — текст PDF BAMF там, где он отличается
    /// (с пометкой «по каталогу BAMF»). Верный ответ, объяснение и картинки те же: порядок вариантов совпадает.
    /// </summary>
    public TestQuestion For(TestCatalogSource source) =>
        source == TestCatalogSource.Bamf && Bamf is { } b
            ? this with { Question = b.Question, Options = b.Options, Source = TestQuestionSource.Bamf }
            : this;
}

/// <summary>
/// Темы для «учить по темам» (шаг 5, E7): 9 тем общих вопросов — по трём полям учебного плана (Anlage 2 EinbTestV:
/// «Leben in der Demokratie», «Geschichte und Verantwortung», «Mensch und Gesellschaft») — и «land» для вопросов о земле.
/// Названия — строки интерфейса <c>LearnTopic_{ключ}</c>.
/// </summary>
public static class TestTopics
{
    public const string State = "land";

    public static readonly IReadOnlyList<string> General =
        ["grundrechte", "staat", "wahlen", "recht", "ns", "teilung", "juedisch", "europa", "gesellschaft"];

    public static bool IsKnown(string key) => key == State || General.Contains(key);
}

/// <summary>
/// Объяснение к вопросу (E3): немецкий и русский, остальные языки — позже. Политика и история — только факты, без оценок
/// партий и политиков. Составлено Claude Code, не проверено.
/// </summary>
public sealed record TestExplanation(string De, string Ru)
{
    /// <summary>Текст на языке страницы: русский — для ru, для остальных пока немецкий.</summary>
    public string For(string lang) => lang == "ru" ? Ru : De;
}

/// <summary>Правила настоящего теста — § 1 EinbTestV.</summary>
public static class TestExamRules
{
    public const int Questions = 33;
    public const int StateQuestions = 3;
    public const int Minutes = 60;
    public const int PassMark = 17;
    public const int Options = 4;
}
