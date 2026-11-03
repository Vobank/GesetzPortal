namespace GesetzPortal.Web.Consultation;

/// <summary>
/// Страницы тем (пункт 4.4, решение владельца 03.11.2026): только локально — на запущенном сайте выключены
/// (appsettings.Production.json), пока тексты не проверил юрист (Q8). Выключены — плитки на главной без ссылки на тему,
/// адрес /{язык}/themen/… — «не найдено».
/// </summary>
public sealed class TopicPageOptions
{
    public const string Section = "Topics";

    public bool Enabled { get; set; } = true;
}
