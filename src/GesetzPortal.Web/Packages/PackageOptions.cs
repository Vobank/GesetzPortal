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

    /// <summary>По умолчанию выключено; включено только в appsettings.Development.json (проверка безопасности 08.11.2026).</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Ответ на странице вопроса — только после входа и из остатка пакета. По умолчанию выключено, чтобы страницу вопроса
    /// можно было проверять у себя без входа; включено в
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

    /// <summary>Вход: в cookie — номер аккаунта и версия входа (<see cref="GesetzPortal.Core.Packages.CustomerAccount.SessionVersion"/>).</summary>
    public static void SignIn(HttpContext context, GesetzPortal.Core.Packages.CustomerAccount account) =>
        context.Response.Cookies.Append(Cookie, Protector(context).Protect($"{account.Id:N}:{account.SessionVersion}", Lifetime), new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            MaxAge = Lifetime,
            Path = "/",
            IsEssential = true,
        });

    public static void SignOut(HttpContext context) => context.Response.Cookies.Delete(Cookie, new CookieOptions { Path = "/" });

    /// <summary>
    /// Номер аккаунта из cookie — только для показа в шапке «Войти / Мой аккаунт». Для действий и личных страниц —
    /// <see cref="CurrentAsync"/> (проверяет, что аккаунт жив и версия входа не устарела).
    /// </summary>
    public static Guid? AccountId(HttpContext? context) => Read(context)?.Id;

    private static (Guid Id, int Version)? Read(HttpContext? context)
    {
        if (context?.Request.Cookies[Cookie] is not { Length: > 0 } value) return null;
        try
        {
            var parts = Protector(context).Unprotect(value).Split(':');
            return parts.Length == 2 && Guid.TryParseExact(parts[0], "N", out var id) && int.TryParse(parts[1], out var version)
                ? (id, version) : null;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null; // поддельная, устаревшая или зашифрованная старым ключом cookie
        }
    }

    /// <summary>Живой аккаунт того, кто вошёл, или null (удалён или после «Выйти» на другом устройстве — null).</summary>
    public static async Task<GesetzPortal.Core.Packages.CustomerAccount?> CurrentAsync(HttpContext? context, CreditLedger ledger, CancellationToken ct) =>
        Read(context) is { } s && await ledger.FindAsync(s.Id, ct) is { } account && account.SessionVersion == s.Version ? account : null;

    /// <summary>Внутренний адрес для возврата после входа (только пути этого сайта).</summary>
    public static string? LocalReturn(string? path) =>
        path is { Length: > 1 } p && p.StartsWith('/') && !p.StartsWith("//", StringComparison.Ordinal) && !p.Contains('\\')
            // «/\t/evil.example»: браузер выбрасывает табуляцию и уходит на чужой сайт (проверка безопасности 08.11.2026)
            && !p.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)) ? p : null;
}
