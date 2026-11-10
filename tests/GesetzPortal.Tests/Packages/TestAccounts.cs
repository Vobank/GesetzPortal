using GesetzPortal.Infrastructure.Accounts;
using GesetzPortal.Infrastructure.Packages;
using GesetzPortal.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Tests.Packages;

/// <summary>
/// Тестовый аккаунт «зарегистрирован и подтвердил адрес» (D73): найти по адресу или создать подтверждённым и выдать
/// бесплатные ответы — как после нажатия «Подтвердить адрес». В проверках без страниц и Identity.
/// </summary>
public static class TestAccounts
{
    public static async Task<AccountUser> SignInAsync(this CreditLedger ledger, GesetzPortalDbContext db, string email, CancellationToken ct)
    {
        email = CreditLedger.NormalizeEmail(email) ?? email;
        if (await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct) is { } existing) return existing;
        var user = new AccountUser
        {
            Id = Guid.NewGuid(), Email = email, NormalizedEmail = email.ToUpperInvariant(), UserName = email,
            NormalizedUserName = email.ToUpperInvariant(), EmailConfirmed = true, SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = DateTimeOffset.UtcNow, LockoutEnabled = true,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        await ledger.GrantFreeAsync(user.Id, email, ct);
        return user;
    }
}
