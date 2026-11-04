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
}
