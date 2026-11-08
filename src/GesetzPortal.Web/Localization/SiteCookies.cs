using GesetzPortal.Core.Localization;

namespace GesetzPortal.Web.Localization;

/// <summary>
/// Cookie сайта (решение W2). Ставятся только по действию посетителя: выбор языка в переключателе или продолжение
/// чтения на языке страницы (задание 08.11.2026) и закрытие подсказки о языке. Нужны для работы этих функций, без согласия (TDDDG § 25 Abs. 2 Nr. 2,
/// [не проверено юристом — Q8]); в Datenschutzerklärung (шаг 9) их надо перечислить.
/// </summary>
public static class SiteCookies
{
    /// <summary>Язык, выбранный посетителем в переключателе ("ru").</summary>
    public const string Language = "gp_lang";

    /// <summary>Посетитель закрыл подсказку о языке.</summary>
    public const string HintOff = "gp_lang_hint";

    public static void Remember(HttpContext context, string name, string value) =>
        context.Response.Cookies.Append(name, value, new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Path = "/",
            MaxAge = TimeSpan.FromDays(365),
        });

    /// <summary>
    /// Посетитель продолжил читать сайт на языке страницы — перешёл по ссылке внутри сайта (Referer — наш адрес), а язык
    /// ещё не выбран и подсказка не закрыта. Это тоже выбор языка (задание владельца 08.11.2026, п. 4): подсказку «This page is
    /// also available in …» больше не показывать и при новом заходе по прямой ссылке. Иначе — null.
    /// </summary>
    public static Language? LanguageKeptWhileReading(HttpContext context)
    {
        if (!HttpMethods.IsGet(context.Request.Method) || HintSuppressed(context)) return null;
        var first = (context.Request.Path.Value ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (!SupportedLanguages.TryGet(first, out var language)) return null;
        return Uri.TryCreate(context.Request.Headers.Referer.ToString(), UriKind.Absolute, out var from)
            && string.Equals(from.Host, context.Request.Host.Host, StringComparison.OrdinalIgnoreCase) ? language : null;
    }

    /// <summary>Язык из cookie выбора, если он поддерживается.</summary>
    public static Language? ChosenLanguage(HttpContext context) =>
        SupportedLanguages.TryGet(context.Request.Cookies[Language], out var language) ? language : null;

    /// <summary>Подсказку о языке не показывать: язык выбран или подсказка закрыта.</summary>
    public static bool HintSuppressed(HttpContext context) =>
        context.Request.Cookies.ContainsKey(Language) || context.Request.Cookies.ContainsKey(HintOff);

    /// <summary>
    /// Безопасный путь возврата на наш сайт: "/ru/gesetze/bgb?x=1" → "ru/gesetze/bgb?x=1" (без ведущей "/").
    /// Чужие адреса ("https://…", "//evil", "/\evil") и пустое значение → "" (главная).
    /// </summary>
    public static string LocalPath(string? returnUrl)
    {
        if (string.IsNullOrEmpty(returnUrl) || returnUrl.Length > 2000) return "";
        if (!returnUrl.StartsWith('/') || returnUrl.StartsWith("//") || returnUrl.StartsWith("/\\")) return "";
        if (returnUrl.Any(char.IsControl)) return "";
        return returnUrl[1..];
    }
}
