namespace GesetzPortal.Web.Learning;

/// <summary>
/// Раздел «Обучение» — подготовка к тесту «Leben in Deutschland» (шаг 8, E7). По умолчанию включён (разработка);
/// на запущенном сайте выключен (appsettings.Production.json), пока владелец не проверит объяснения и юрист не ответит
/// про каталог BAMF и картинки (Q24).
/// </summary>
public sealed class LearningOptions
{
    public const string Section = "Learning";

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Источник текста каталога (D43): Anlage — вариант 1 (по умолчанию, текст Anlage 1 EinbTestV, из BAMF — только
    /// изменившиеся факты), Bamf — вариант 2 (версия PDF BAMF). Решает владелец после ответа юриста (§§ 87a–87c UrhG).
    /// </summary>
    public GesetzPortal.Core.Learning.TestCatalogSource CatalogSource { get; set; } = GesetzPortal.Core.Learning.TestCatalogSource.Anlage;

    /// <summary>Каталог вопросов в выбранном варианте источника.</summary>
    public GesetzPortal.Infrastructure.Learning.EinbuergerungstestCatalogData Catalog =>
        GesetzPortal.Infrastructure.Learning.EinbuergerungstestCatalog.Load(CatalogSource);
}

/// <summary>Адреса страниц подготовки к тесту.</summary>
public static class LearnLinks
{
    public static string Home(string lang) => $"/{lang}/lernen/einbuergerungstest";

    public static string Topic(string lang, string topic, string? state = null) =>
        $"{Home(lang)}/thema/{topic}" + (state is null ? "" : $"?land={state}");

    public static string Question(string lang, string id, string? topic = null, int? answer = null)
    {
        var query = new List<string>();
        if (topic is not null) query.Add($"thema={topic}");
        if (answer is not null) query.Add($"antwort={answer}");
        return $"{Home(lang)}/frage/{id}" + (query.Count > 0 ? "?" + string.Join('&', query) : "");
    }

    public static string Exam(string lang, string? state = null) => $"{Home(lang)}/pruefung" + (state is null ? "" : $"?land={state}");

    public static string ExamResult(string lang) => $"{Home(lang)}/pruefung/auswertung";

    /// <summary>Карточки терминов из глоссария (пункт 7, 05.11.2026).</summary>
    public static string Cards(string lang) => $"/{lang}/lernen/karten";

    /// <summary>«Мой путь подготовки»: история и ошибки — только в браузере (Q28, вариант А для обучения).</summary>
    public static string MyPath(string lang) => $"{Home(lang)}/mein-weg";
}
