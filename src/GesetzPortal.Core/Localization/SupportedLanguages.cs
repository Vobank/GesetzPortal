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

    /// <summary>Язык из первого сегмента адреса: "/ru/gesetze/bgb" → ru. null — сегмент не язык.</summary>
    public static Language? FromPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        var trimmed = path.AsSpan().TrimStart('/');
        var slash = trimmed.IndexOf('/');
        var first = (slash < 0 ? trimmed : trimmed[..slash]).ToString();
        return TryGet(first, out var language) ? language : null;
    }

    /// <summary>
    /// Лучший поддерживаемый язык по заголовку Accept-Language ("ru-RU,ru;q=0.9,en;q=0.8"):
    /// по убыванию веса q, региональный вариант сводится к языку ("pt-BR" → pt). null — ничего не подошло.
    /// </summary>
    /// <param name="among">Из каких языков выбирать (например, только видимые на сайте); null — из всех.</param>
    public static Language? BestMatch(string? acceptLanguage, IReadOnlyCollection<Language>? among = null)
    {
        if (string.IsNullOrWhiteSpace(acceptLanguage)) return null;

        var candidates = new List<(string Code, double Q, int Index)>();
        var parts = acceptLanguage.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var i = 0; i < parts.Length; i++)
        {
            var pieces = parts[i].Split(';', StringSplitOptions.TrimEntries);
            var tag = pieces[0];
            var q = 1.0;
            foreach (var p in pieces.Skip(1))
            {
                if (p.StartsWith("q=", StringComparison.OrdinalIgnoreCase)
                    && double.TryParse(p[2..], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                    q = parsed;
            }
            if (q <= 0 || tag.Length == 0 || tag == "*") continue;
            var dash = tag.IndexOf('-');
            candidates.Add((dash > 0 ? tag[..dash] : tag, q, i));
        }

        foreach (var c in candidates.OrderByDescending(c => c.Q).ThenBy(c => c.Index))
            if (TryGet(c.Code, out var language) && (among is null || among.Contains(language))) return language;
        return null;
    }
}
