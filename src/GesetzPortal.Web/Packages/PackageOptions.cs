using GesetzPortal.Infrastructure.Packages;
using Microsoft.AspNetCore.DataProtection;

namespace GesetzPortal.Web.Packages;

/// <summary>
/// Платные пакеты консультаций (шаг h, 07.11.2026). По умолчанию включены (разработка); на запущенном сайте выключены
/// (appsettings.Production.json) — включать только после письменного заключения юриста по RDG (этап 3, D29), с
/// настоящими почтой и платёжным сервисом. Оплата — только «тестовый банк» в коде, без аккаунтов у платёжных сервисов.
/// Цены и все тексты — Infrastructure/Packages/packages.json.
/// </summary>
public sealed class PackageOptions
{
    public const string Section = "Packages";

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Ответ на странице вопроса — только после входа и из остатка пакета. По умолчанию выключено, чтобы страницу вопроса
    /// можно было проверять у себя без входа (ссылка для входа в разработке — только в журнале сайта); включено в
    /// проверках в браузере.
    /// </summary>
    public bool QuestionsNeedCredits { get; set; }

    /// <summary>Связь страницы вопроса с пакетами действует.</summary>
    public bool ChargeQuestions => Enabled && QuestionsNeedCredits;
}

/// <summary>
/// Кто вошёл: cookie с номером аккаунта, зашифрованным ASP.NET Data Protection, на 30 дней. Других данных в cookie нет.
/// </summary>
public static class AccountSession
{
    public const string Cookie = "gp_konto";
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    private static ITimeLimitedDataProtector Protector(HttpContext context) =>
        context.RequestServices.GetRequiredService<IDataProtectionProvider>().CreateProtector("GesetzPortal.Konto.v1").ToTimeLimitedDataProtector();

    public static void SignIn(HttpContext context, Guid accountId) =>
        context.Response.Cookies.Append(Cookie, Protector(context).Protect(accountId.ToString("N"), Lifetime), new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            MaxAge = Lifetime,
            Path = "/",
            IsEssential = true,
        });

    public static void SignOut(HttpContext context) => context.Response.Cookies.Delete(Cookie, new CookieOptions { Path = "/" });

    /// <summary>Номер аккаунта из cookie (без проверки, что аккаунт не удалён — это <see cref="CurrentAsync"/>).</summary>
    public static Guid? AccountId(HttpContext? context)
    {
        if (context?.Request.Cookies[Cookie] is not { Length: > 0 } value) return null;
        try
        {
            return Guid.TryParseExact(Protector(context).Unprotect(value), "N", out var id) ? id : null;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null; // поддельная, устаревшая или зашифрованная старым ключом cookie
        }
    }

    /// <summary>Живой аккаунт того, кто вошёл, или null.</summary>
    public static async Task<GesetzPortal.Core.Packages.CustomerAccount?> CurrentAsync(HttpContext? context, CreditLedger ledger, CancellationToken ct) =>
        AccountId(context) is { } id ? await ledger.FindAsync(id, ct) : null;

    /// <summary>Внутренний адрес для возврата после входа (только пути этого сайта).</summary>
    public static string? LocalReturn(string? path) =>
        path is { Length: > 1 } p && p.StartsWith('/') && !p.StartsWith("//", StringComparison.Ordinal) && !p.Contains('\\') ? p : null;
}
