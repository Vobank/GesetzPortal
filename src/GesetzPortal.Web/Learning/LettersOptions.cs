namespace GesetzPortal.Web.Learning;

/// <summary>
/// Словарь писем (E8, E11): страницы <c>/{язык}/briefe</c>. По умолчанию включён (разработка); на запущенном сайте выключен
/// (appsettings.Production.json) — черновик, до проверки владельцем и юристом (решение владельца 05.11.2026).
/// </summary>
public sealed class LettersOptions
{
    public const string Section = "Letters";

    public bool Enabled { get; set; } = true;
}

/// <summary>Адреса страниц словаря писем.</summary>
public static class LetterLinks
{
    public static string Home(string lang) => $"/{lang}/briefe";

    public static string Letter(string lang, string key) => $"{Home(lang)}/{key}";
}
