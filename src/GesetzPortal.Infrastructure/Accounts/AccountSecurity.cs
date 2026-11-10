using GesetzPortal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure.Accounts;

/// <summary>
/// Пароль (решение владельца 10.11.2026): от 10 знаков, без правил «заглавная + цифра»; не из списка частых паролей
/// (SecLists/NCSC, проверка только у нас — пароль никуда не отправляется); не длиннее 128 знаков; не совпадает с адресом
/// e-mail и не содержит его. Длину «от 10» проверяет сам Identity (Password.RequiredLength).
/// </summary>
public sealed class AccountPasswordValidator : IPasswordValidator<AccountUser>
{
    public const int MinLength = 10;
    public const int MaxLength = 128;

    public const string CommonCode = "PasswordCommon";
    public const string TooLongCode = "PasswordTooLong";
    public const string LikeEmailCode = "PasswordLikeEmail";

    private static readonly Lazy<HashSet<string>> Common = new(Load);

    public static bool IsCommon(string password) => Common.Value.Contains(password.Trim().ToLowerInvariant());

    public Task<IdentityResult> ValidateAsync(UserManager<AccountUser> manager, AccountUser user, string? password)
    {
        password ??= "";
        var errors = new List<IdentityError>();
        if (password.Length > MaxLength) errors.Add(new IdentityError { Code = TooLongCode, Description = "Password is too long." });
        if (IsCommon(password)) errors.Add(new IdentityError { Code = CommonCode, Description = "Password is too common." });
        if (user.Email is { Length: > 0 } email)
        {
            var lower = password.ToLowerInvariant();
            var local = email[..Math.Max(0, email.IndexOf('@'))].ToLowerInvariant();
            if (lower == email.ToLowerInvariant() || (local.Length >= 4 && lower.Contains(local, StringComparison.Ordinal)))
                errors.Add(new IdentityError { Code = LikeEmailCode, Description = "Password contains the email address." });
        }
        return Task.FromResult(errors.Count == 0 ? IdentityResult.Success : IdentityResult.Failed([.. errors]));
    }

    private static HashSet<string> Load()
    {
        using var stream = typeof(AccountPasswordValidator).Assembly.GetManifestResourceStream("GesetzPortal.Infrastructure.Accounts.common-passwords.txt")
            ?? throw new InvalidOperationException("Нет списка частых паролей");
        using var reader = new StreamReader(stream);
        var set = new HashSet<string>(StringComparer.Ordinal) { "gesetzportal", "gesetzportal1", "gesetzportal123" };
        while (reader.ReadLine() is { } line)
            if (line.Length > 0) set.Add(line);
        return set;
    }
}

/// <summary>Служебные действия с аккаунтами вне Identity.</summary>
public sealed class AccountStore(GesetzPortalDbContext db, TimeProvider time)
{
    /// <summary>Неподтверждённые регистрации удаляются через 7 дней (решение владельца 10.11.2026).</summary>
    public static readonly TimeSpan UnconfirmedLifetime = TimeSpan.FromDays(7);

    /// <summary>
    /// Удалить неподтверждённые регистрации старше 7 дней — целиком (у них не может быть дел, заказов и остатка: без
    /// подтверждения войти нельзя). Удалённые аккаунты (строка без адреса для квитанций) не трогаются.
    /// </summary>
    public async Task<int> DeleteUnconfirmedAsync(CancellationToken ct)
    {
        var before = time.GetUtcNow() - UnconfirmedLifetime;
        return await db.Users
            .Where(u => !u.EmailConfirmed && u.DeletedAt == null && u.CreatedAt < before
                && !db.CreditEntries.Any(e => e.AccountId == u.Id) && !db.PackageOrders.Any(o => o.AccountId == u.Id))
            .ExecuteDeleteAsync(ct);
    }

    /// <summary>Смены e-mail старше 7 дней (ссылка «Это был не я» уже не действует) — прежние адреса больше не храним.</summary>
    public async Task<int> DeleteOldEmailChangesAsync(CancellationToken ct)
    {
        var before = time.GetUtcNow() - EmailChangeRevertLifetime;
        return await db.AccountEmailChanges.Where(c => c.ChangedAt < before).ExecuteDeleteAsync(ct);
    }

    /// <summary>Сколько действует ссылка «Это был не я» в письме на прежний адрес.</summary>
    public static readonly TimeSpan EmailChangeRevertLifetime = TimeSpan.FromDays(7);
}
