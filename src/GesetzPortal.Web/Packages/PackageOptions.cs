using GesetzPortal.Infrastructure.Packages;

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
/// Кто вошёл (D73): cookie входа ASP.NET Core Identity — в ней номер аккаунта и «печать безопасности». Личные страницы и
/// действия сверяют печать с базой при каждом запросе: после «Выйти везде», смены пароля или удаления старые копии cookie
/// сразу не действуют.
/// </summary>
public static class AccountSession
{
    /// <summary>Где Identity кладёт «печать безопасности» в cookie входа.</summary>
    public const string StampClaim = "AspNet.Identity.SecurityStamp";

    /// <summary>
    /// Номер аккаунта из cookie — только для показа в шапке «Войти / Мой аккаунт». Для действий и личных страниц —
    /// <see cref="CurrentAsync"/> (проверяет, что аккаунт жив и печать не устарела).
    /// </summary>
    public static Guid? AccountId(HttpContext? context) =>
        context?.User is { Identity.IsAuthenticated: true } user
        && Guid.TryParse(user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

    /// <summary>Живой подтверждённый аккаунт того, кто вошёл, или null.</summary>
    public static async Task<GesetzPortal.Infrastructure.Accounts.AccountUser?> CurrentAsync(HttpContext? context, CreditLedger ledger, CancellationToken ct)
    {
        if (AccountId(context) is not { } id) return null;
        var stamp = context!.User.FindFirst(StampClaim)?.Value;
        return await ledger.FindAsync(id, ct) is { EmailConfirmed: true } account && stamp is not null && account.SecurityStamp == stamp ? account : null;
    }

    /// <summary>Внутренний адрес для возврата после входа (только пути этого сайта).</summary>
    public static string? LocalReturn(string? path) =>
        path is { Length: > 1 } p && p.StartsWith('/') && !p.StartsWith("//", StringComparison.Ordinal) && !p.Contains('\\')
            // «/\t/evil.example»: браузер выбрасывает табуляцию и уходит на чужой сайт (проверка безопасности 08.11.2026)
            && !p.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)) ? p : null;
}
