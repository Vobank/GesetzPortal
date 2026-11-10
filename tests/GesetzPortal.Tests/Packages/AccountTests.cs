using GesetzPortal.Infrastructure.Accounts;
using GesetzPortal.Infrastructure.Packages;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Web.Accounts;
using GesetzPortal.Web.Consultation;
using GesetzPortal.Tests.Translation;
using Microsoft.EntityFrameworkCore;

namespace GesetzPortal.Tests.Packages;

/// <summary>Аккаунты (D73): пароль, ограничение частоты, очистка неподтверждённых регистраций, коды из писем.</summary>
public class AccountTests
{
    private static async Task<IReadOnlyList<string>> ErrorsAsync(string password, string email = "anna.muster@example.de")
    {
        var result = await new AccountPasswordValidator().ValidateAsync(null!, new AccountUser { Email = email }, password);
        return result.Errors.Select(e => e.Code).ToList();
    }

    [Theory]
    [InlineData("1234567890")]
    [InlineData("qwertzuiop")]
    [InlineData("Passwort123")]
    [InlineData("ICHLIEBEDICH")]
    [InlineData("gesetzportal123")]
    public async Task Common_passwords_are_rejected(string password) =>
        Assert.Contains(AccountPasswordValidator.CommonCode, await ErrorsAsync(password));

    [Theory]
    [InlineData("Lindenbaum-Sommerwiese-42")]
    [InlineData("три слова подряд")]
    [InlineData("pferd batterie heftklammer")]
    public async Task Long_uncommon_passwords_pass_without_composition_rules(string password) =>
        Assert.Empty(await ErrorsAsync(password));

    [Fact]
    public async Task Too_long_and_email_like_passwords_are_rejected()
    {
        Assert.Contains(AccountPasswordValidator.TooLongCode, await ErrorsAsync(new string('x', 129) + "Z9"));
        Assert.Contains(AccountPasswordValidator.LikeEmailCode, await ErrorsAsync("anna.muster@example.de"));
        Assert.Contains(AccountPasswordValidator.LikeEmailCode, await ErrorsAsync("anna.muster-2026!"));
    }

    [Fact]
    public void The_common_list_is_loaded_from_the_embedded_file()
    {
        Assert.True(AccountPasswordValidator.IsCommon("PASSWORD123"));
        Assert.False(AccountPasswordValidator.IsCommon("Lindenbaum-Sommerwiese-42"));
    }

    [Theory]
    [InlineData("/ru/konto/anmelden", "POST", "konto")]
    [InlineData("/de/konto/registrieren", "POST", "konto")]
    [InlineData("/de/konto/passwort-vergessen", "POST", "konto")]
    [InlineData("/ru/konto-aktion/abmelden", "POST", "konto")]
    [InlineData("/ru/konto/anmelden", "GET", null)]
    [InlineData("/ru/konto/fragen/abc", "POST", null)]
    public void Account_forms_are_rate_limited(string path, string method, string? kind) =>
        Assert.Equal(kind, SecurityHeaders.Kind(path, method));

    [Theory]
    [InlineData("CfDJ8+abc/def==")]
    [InlineData("простой")]
    public void Codes_survive_the_link(string code) =>
        Assert.Equal(code, AccountMailer.DecodeCode(AccountMailer.EncodeCode(code)));

    [Fact]
    public void Broken_codes_are_rejected() => Assert.Null(AccountMailer.DecodeCode("%%%"));

    [Fact]
    public void Mails_to_one_address_are_limited_per_hour()
    {
        var throttle = new MailThrottle(new AccountOptions { MailsPerAddressPerHour = 2 });
        Assert.True(throttle.TryAcquire("anna@example.de"));
        Assert.True(throttle.TryAcquire("ANNA@example.de "));
        Assert.False(throttle.TryAcquire("anna@example.de"));
        Assert.True(throttle.TryAcquire("bert@example.de"));
    }

    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [DbFact]
    public async Task Unconfirmed_registrations_are_deleted_after_seven_days()
    {
        await CreditLedgerDbTests.WithTempDatabaseAsync(async options =>
        {
            var now = new DateTimeOffset(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);
            AccountUser User(string email, bool confirmed, int daysAgo, bool deleted = false) => new()
            {
                Id = Guid.NewGuid(), Email = deleted ? null : email, NormalizedEmail = deleted ? null : email.ToUpperInvariant(),
                UserName = email, NormalizedUserName = email.ToUpperInvariant(), EmailConfirmed = confirmed,
                CreatedAt = now.AddDays(-daysAgo), DeletedAt = deleted ? now.AddDays(-1) : null, SecurityStamp = "s",
            };
            await using (var db = new GesetzPortalDbContext(options))
            {
                db.Users.AddRange(
                    User("old@example.de", confirmed: false, daysAgo: 8),      // удалить
                    User("fresh@example.de", confirmed: false, daysAgo: 6),    // ещё ждёт
                    User("done@example.de", confirmed: true, daysAgo: 30),     // подтверждён
                    User("gone@example.de", confirmed: false, daysAgo: 30, deleted: true)); // удалённый — строка для квитанций
                await db.SaveChangesAsync();
            }
            await using (var db = new GesetzPortalDbContext(options))
            {
                Assert.Equal(1, await new AccountStore(db, new ManualTime(now)).DeleteUnconfirmedAsync(CancellationToken.None));
                var left = await db.Users.Select(u => u.UserName).OrderBy(n => n).ToListAsync();
                Assert.Equal(["done@example.de", "fresh@example.de", "gone@example.de"], left);
            }
        });
    }

    [DbFact]
    public async Task Free_answers_are_granted_once_on_confirmation()
    {
        await CreditLedgerDbTests.WithTempDatabaseAsync(async options =>
        {
            var offer = PackageOffer.Load();
            await using var db = new GesetzPortalDbContext(options);
            var ledger = new CreditLedger(db, offer, TimeProvider.System);
            var user = await ledger.SignInAsync(db, "anna@example.de", CancellationToken.None);
            Assert.Equal(offer.FreeCreditsOnSignup, await ledger.BalanceAsync(user.Id, CancellationToken.None));
            // Повторное подтверждение (или сброс пароля) — новых бесплатных нет
            Assert.False(await ledger.GrantFreeAsync(user.Id, "anna@example.de", CancellationToken.None));
            Assert.Equal(offer.FreeCreditsOnSignup, await ledger.BalanceAsync(user.Id, CancellationToken.None));
        });
    }
}
