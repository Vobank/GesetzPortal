using Microsoft.AspNetCore.DataProtection;

namespace GesetzPortal.Web.Packages;

/// <summary>
/// Ссылка для входа прямо на странице — <b>только в режиме Development</b> (задание владельца 08.11.2026, п. 4): писем
/// пока нет, а искать ссылку в журнале сайта неудобно. После «Прислать ссылку» адрес кладётся в короткую зашифрованную
/// cookie (10 минут), страница «Вход» показывает его и сразу удаляет cookie. В любом другом режиме (Production, Staging)
/// ничего не записывается и не показывается — даже если такая cookie пришла (тест <c>DevelopmentLoginLinkTests</c>).
/// </summary>
public static class DevelopmentLoginLink
{
    public const string Cookie = "gp_dev_link";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private static bool IsDevelopment(HttpContext context) =>
        context.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment();

    private static ITimeLimitedDataProtector Protector(HttpContext context) =>
        context.RequestServices.GetRequiredService<IDataProtectionProvider>().CreateProtector("GesetzPortal.DevLoginLink.v1").ToTimeLimitedDataProtector();

    /// <summary>Запомнить ссылку для показа на странице (в Development; иначе — ничего).</summary>
    public static void Remember(HttpContext context, string url)
    {
        if (!IsDevelopment(context)) return;
        context.Response.Cookies.Append(Cookie, Protector(context).Protect(url, Lifetime), new CookieOptions
        {
            HttpOnly = true, Secure = context.Request.IsHttps, SameSite = SameSiteMode.Strict, MaxAge = Lifetime, Path = "/",
        });
    }

    /// <summary>Ссылка для показа (в Development; иначе — всегда null). Cookie удаляется.</summary>
    public static string? Take(HttpContext? context)
    {
        if (context is null || !IsDevelopment(context) || context.Request.Cookies[Cookie] is not { Length: > 0 } value) return null;
        if (!context.Response.HasStarted) context.Response.Cookies.Delete(Cookie, new CookieOptions { Path = "/" });
        try
        {
            var url = Protector(context).Unprotect(value);
            return Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Host == context.Request.Host.Host ? url : null;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}
