using System.Text;
using GesetzPortal.Infrastructure.Accounts;
using GesetzPortal.Web.Consultation;
using GesetzPortal.Web.Mail;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;

namespace GesetzPortal.Web.Accounts;

/// <summary>
/// Не больше <see cref="AccountOptions.MailsPerAddressPerHour"/> писем в час на один адрес: сайтом нельзя завалить чужой ящик.
/// Сверх предела письмо молча не уходит — ответ страницы тот же. Адрес — только ключ счётчика в памяти (хеш), нигде не пишется.
/// </summary>
public sealed class MailThrottle(AccountOptions options)
{
    private readonly MemoryCache _counts = new(new MemoryCacheOptions { SizeLimit = 50_000 });
    private readonly Lock _lock = new();

    public bool TryAcquire(string email)
    {
        var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant())));
        lock (_lock)
        {
            var count = _counts.TryGetValue(key, out int n) ? n : 0;
            if (count >= options.MailsPerAddressPerHour) return false;
            _counts.Set(key, count + 1, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1), Size = 1 });
            return true;
        }
    }
}

/// <summary>Письма аккаунта со ссылками: адрес сайта, подписанный код из Identity, язык аккаунта.</summary>
public sealed class AccountMailer(UserManager<AccountUser> users, MailOutbox outbox, MailThrottle throttle, SeoOptions seo)
{
    /// <summary>Адрес сайта для ссылок — из настройки Seo:PublicBaseUrl, если задан: заголовок Host подделывается (D67).</summary>
    public string SiteBase(HttpContext context) =>
        seo.PublicBaseUrl is { Length: > 0 } configured ? configured.TrimEnd('/') : $"{context.Request.Scheme}://{context.Request.Host}";

    /// <summary>Код из Identity для адреса ссылки (в нём бывают «+», «/», «=»).</summary>
    public static string EncodeCode(string code) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));

    public static string? DecodeCode(string? code)
    {
        if (string.IsNullOrEmpty(code)) return null;
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string Back(string? zurueck) => zurueck is null ? "" : "&zurueck=" + Uri.EscapeDataString(zurueck);

    /// <summary>«Подтвердите адрес» — при регистрации и повторно.</summary>
    public async Task SendConfirmationAsync(HttpContext context, AccountUser user, string? zurueck)
    {
        if (user.Email is not { } email || !throttle.TryAcquire(email)) return;
        var code = EncodeCode(await users.GenerateEmailConfirmationTokenAsync(user));
        var url = $"{SiteBase(context)}/{user.Language}/konto/bestaetigen?id={user.Id:N}&code={code}{Back(zurueck)}";
        await outbox.SendAsync(email, AccountMails.ConfirmEmail, AccountMails.Confirm(user.Language, url));
    }

    /// <summary>Кто-то регистрируется с занятым адресом — владельцу адреса «уже зарегистрирован, войдите».</summary>
    public async Task SendAlreadyRegisteredAsync(HttpContext context, AccountUser user)
    {
        if (user.Email is not { } email || !throttle.TryAcquire(email)) return;
        await outbox.SendAsync(email, AccountMails.AlreadyRegistered, AccountMails.Exists(user.Language, $"{SiteBase(context)}/{user.Language}/konto/anmelden"));
    }

    public async Task SendResetAsync(HttpContext context, AccountUser user)
    {
        if (user.Email is not { } email || !throttle.TryAcquire(email)) return;
        var code = EncodeCode(await users.GeneratePasswordResetTokenAsync(user));
        var url = $"{SiteBase(context)}/{user.Language}/konto/passwort-neu?id={user.Id:N}&code={code}";
        await outbox.SendAsync(email, AccountMails.PasswordReset, AccountMails.Reset(user.Language, url));
    }

    /// <summary>Ссылка «Подтвердите новый адрес» — на новый адрес, на языке аккаунта (24 часа).</summary>
    public async Task SendConfirmNewEmailAsync(HttpContext context, AccountUser user, string newEmail)
    {
        if (!throttle.TryAcquire(newEmail)) return;
        var code = EncodeCode(await users.GenerateChangeEmailTokenAsync(user, newEmail));
        var url = $"{SiteBase(context)}/{user.Language}/konto/email-bestaetigen?id={user.Id:N}&email={Uri.EscapeDataString(newEmail)}&code={code}";
        await outbox.SendAsync(newEmail, AccountMails.ConfirmNewEmail, AccountMails.NewEmail(user.Language, url));
    }

    /// <summary>На прежний адрес: «адрес изменён» и ссылка «Это был не я» (7 дней).</summary>
    public Task SendEmailChangedAsync(HttpContext context, string oldEmail, string language, string newEmail, string revertToken) =>
        outbox.SendAsync(oldEmail, AccountMails.EmailChanged, AccountMails.EmailWasChanged(language, newEmail, DateTimeOffset.UtcNow,
            $"{SiteBase(context)}/{language}/konto/email-zuruecknehmen?c={Uri.EscapeDataString(revertToken)}"));

    /// <summary>Изменения входа (двухфакторный вход, passkeys, резервные коды): <paramref name="changeKey"/> — строка «Mail_Security_…».</summary>
    public async Task SendSecurityChangedAsync(HttpContext context, AccountUser user, string changeKey, params object[] args)
    {
        if (user.Email is not { } email) return;
        await outbox.SendAsync(email, AccountMails.SecurityChanged, AccountMails.Security(user.Language,
            MailText.Get(user.Language, changeKey, args), DateTimeOffset.UtcNow, $"{SiteBase(context)}/{user.Language}/konto/sicherheit"));
    }

    /// <summary>Уведомление «пароль изменён» — без предела: его вызывает только сам владелец аккаунта.</summary>
    public async Task SendPasswordChangedAsync(HttpContext context, AccountUser user)
    {
        if (user.Email is not { } email) return;
        await outbox.SendAsync(email, AccountMails.PasswordChanged,
            AccountMails.PasswordWasChanged(user.Language, DateTimeOffset.UtcNow, $"{SiteBase(context)}/{user.Language}/konto/passwort-vergessen"));
    }
}
