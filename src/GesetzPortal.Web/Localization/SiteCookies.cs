using GesetzPortal.Core.Localization;

namespace GesetzPortal.Web.Localization;

/// <summary>
/// Cookie сайта (решение W2). Ставятся только по действию посетителя: выбор языка в переключателе
/// и закрытие подсказки о языке. Нужны для работы этих функций, без согласия (TDDDG § 25 Abs. 2 Nr. 2,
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
