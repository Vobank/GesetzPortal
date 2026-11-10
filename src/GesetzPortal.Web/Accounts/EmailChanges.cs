using GesetzPortal.Infrastructure.Accounts;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Web.Accounts;

/// <summary>
/// Смена e-mail (D73): новый адрес действует только после подтверждения ссылкой с него; на прежний адрес — уведомление со
/// ссылкой «Это был не я» (решение владельца 10.11.2026), которая возвращает прежний адрес и закрывает вход везде.
/// </summary>
public sealed class EmailChanges(UserManager<AccountUser> users, GesetzPortalDbContext db, IDataProtectionProvider protection, TimeProvider time)
{
    private ITimeLimitedDataProtector Protector => protection.CreateProtector("GesetzPortal.EmailRevert.v1").ToTimeLimitedDataProtector();

    /// <summary>Подтвердить новый адрес: сменить e-mail и имя входа, записать смену; вернуть код ссылки «Это был не я».</summary>
    public async Task<(bool Ok, string? OldEmail, string? RevertToken)> ConfirmAsync(AccountUser user, string newEmail, string code)
    {
        if (user.Email is not { } oldEmail) return (false, null, null);
        var changed = await users.ChangeEmailAsync(user, newEmail, code);
        if (!changed.Succeeded) return (false, null, null);
        await users.SetUserNameAsync(user, newEmail);
        var change = new AccountEmailChange
        {
            Id = Guid.NewGuid(), UserId = user.Id, OldEmail = oldEmail, NewEmail = newEmail, ChangedAt = time.GetUtcNow(),
        };
        db.AccountEmailChanges.Add(change);
        await db.SaveChangesAsync();
        return (true, oldEmail, Protector.Protect(change.Id.ToString("N"), AccountStore.EmailChangeRevertLifetime));
    }

    /// <summary>Смена по ссылке «Это был не я», если ссылка верна, не устарела и ещё не использована.</summary>
    public async Task<AccountEmailChange?> FindForRevertAsync(string? token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        try
        {
            if (!Guid.TryParseExact(Protector.Unprotect(token), "N", out var id)) return null;
            return await db.AccountEmailChanges.FirstOrDefaultAsync(c => c.Id == id && c.RevertedAt == null);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    /// <summary>
    /// «Это был не я»: прежний адрес возвращается (подтверждённым); пароль удаляется, двухфакторный вход и passkeys
    /// сбрасываются, вход везде закрывается — тот, кто сменил адрес, больше не войдёт. Вернуть код сброса пароля.
    /// </summary>
    public async Task<(AccountUser User, string ResetCode)?> RevertAsync(AccountEmailChange change)
    {
        if (await users.FindByIdAsync(change.UserId.ToString()) is not { DeletedAt: null } user) return null;
        // Прежний адрес за это время занял другой аккаунт — вернуть нельзя
        if (await users.FindByEmailAsync(change.OldEmail) is { } other && other.Id != user.Id) return null;

        user.Email = change.OldEmail;
        user.NormalizedEmail = users.NormalizeEmail(change.OldEmail);
        user.UserName = change.OldEmail;
        user.NormalizedUserName = users.NormalizeName(change.OldEmail);
        user.EmailConfirmed = true;
        user.PasswordHash = null;
        user.TwoFactorEnabled = false;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded) return null;
        await db.UserTokens.Where(t => t.UserId == user.Id).ExecuteDeleteAsync();      // ключ приложения и резервные коды
        await db.UserPasskeys.Where(p => p.UserId == user.Id).ExecuteDeleteAsync();
        await users.UpdateSecurityStampAsync(user);                                       // вход везде закрыт

        change.RevertedAt = time.GetUtcNow();
        db.AccountEmailChanges.Update(change);
        await db.SaveChangesAsync();
        return (user, await users.GeneratePasswordResetTokenAsync(user));
    }
}
