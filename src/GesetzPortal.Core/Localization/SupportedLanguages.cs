using System.Diagnostics.CodeAnalysis;

namespace GesetzPortal.Core.Localization;

/// <summary>Язык интерфейса и ответов.</summary>
/// <param name="Code">Код ISO 639-1, он же префикс в URL: "/ru/".</param>
/// <param name="EnglishName">Название по-английски, для служебных целей.</param>
/// <param name="NativeName">Название на самом языке, для переключателя языков.</param>
/// <param name="IsRightToLeft">Письмо справа налево (арабский, фарси). Вёрстка поддерживает это с первого дня.</param>
public sealed record Language(string Code, string EnglishName, string NativeName, bool IsRightToLeft = false);

/// <summary>
/// Языки сайта. Первая волна — 12 языков. Новый язык добавляется строкой здесь,
/// файлом ресурсов интерфейса и переводами в глоссарии; остальной код не меняется.
/// </summary>
public static class SupportedLanguages
{
    /// <summary>Язык оригинала законов и язык по умолчанию.</summary>
    public static readonly Language German = new("de", "German", "Deutsch");

    public static readonly IReadOnlyList<Language> All =
    [
        German,
        new("en", "English", "English"),
        new("ru", "Russian", "Русский"),
        new("uk", "Ukrainian", "Українська"),
        new("tr", "Turkish", "Türkçe"),
        new("pl", "Polish", "Polski"),
        new("ro", "Romanian", "Română"),
        new("it", "Italian", "Italiano"),
        new("es", "Spanish", "Español"),
        new("fr", "French", "Français"),
        new("pt", "Portuguese", "Português"),
        new("hr", "Croatian", "Hrvatski"),
    ];

    private static readonly Dictionary<string, Language> ByCode =
        All.ToDictionary(l => l.Code, StringComparer.OrdinalIgnoreCase);

    public static bool TryGet(string? code, [NotNullWhen(true)] out Language? language)
    {
        language = null;
        return code is not null && ByCode.TryGetValue(code, out language);
    }

    public static bool IsSupported(string? code) => code is not null && ByCode.ContainsKey(code);
}
