namespace GesetzPortal.Web.Legal;

/// <summary>
/// Юридические страницы (выходные 07.11.2026, шаг b): <c>/{язык}/impressum</c> и <c>/{язык}/datenschutz</c> и ссылки в
/// подвале. Тексты — черновики (docs/legal/*-Entwurf*), личные данные — местами [Name], [Anschrift], [E-Mail]; проверяют
/// владелец и юрист (A7). По умолчанию включены (разработка); на запущенном сайте выключены (appsettings.Production.json)
/// — включить, когда владелец заполнит данные и юрист посмотрит текст.
/// </summary>
public sealed class LegalPagesOptions
{
    public const string Section = "LegalPages";

    public bool Enabled { get; set; } = true;
}

/// <summary>Адреса юридических страниц.</summary>
public static class LegalLinks
{
    public static string Impressum(string lang) => $"/{lang}/impressum";

    public static string Privacy(string lang) => $"/{lang}/datenschutz";
}
