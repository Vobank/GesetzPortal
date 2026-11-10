using GesetzPortal.Infrastructure.Packages;

namespace GesetzPortal.Web.Mail;

/// <summary>
/// Все письма аккаунта (аккаунты, шаг 1, 10.11.2026) — служебные, на языке аккаунта. Рассылок нет.
/// Виды писем — <see cref="Kinds"/>; тексты — SharedResource*.resx, ключи «Mail_…».
/// </summary>
public static class AccountMails
{
    public const string ConfirmEmail = "confirm-email";
    public const string AlreadyRegistered = "already-registered";
    public const string PasswordReset = "password-reset";
    public const string PasswordChanged = "password-changed";
    public const string ConfirmNewEmail = "confirm-new-email";
    public const string EmailChanged = "email-changed";
    public const string SecurityChanged = "security-changed";
    public const string AccountDeleted = "account-deleted";
    public const string Withdrawal = "withdrawal";

    public static readonly IReadOnlyList<string> Kinds =
        [ConfirmEmail, AlreadyRegistered, PasswordReset, PasswordChanged, ConfirmNewEmail, EmailChanged, SecurityChanged, AccountDeleted, Withdrawal];

    private static string T(string lang, string key, params object[] args) => MailText.Get(lang, key, args);

    public static MailLetter Confirm(string lang, string url) =>
        MailComposer.Letter(lang, T(lang, "Mail_Confirm_Subject"), T(lang, "Mail_Confirm_Subject"),
            [T(lang, "Mail_Confirm_P1")], new MailButton(T(lang, "Mail_Confirm_Button"), url), T(lang, "Mail_Confirm_Note"));

    public static MailLetter Exists(string lang, string loginUrl) =>
        MailComposer.Letter(lang, T(lang, "Mail_Exists_Subject"), T(lang, "Mail_Exists_Heading"),
            [T(lang, "Mail_Exists_P1"), T(lang, "Mail_Exists_P2")], new MailButton(T(lang, "Mail_Exists_Button"), loginUrl), T(lang, "Mail_Exists_Note"));

    public static MailLetter Reset(string lang, string url) =>
        MailComposer.Letter(lang, T(lang, "Mail_Reset_Subject"), T(lang, "Mail_Reset_Heading"),
            [T(lang, "Mail_Reset_P1")], new MailButton(T(lang, "Mail_Reset_Button"), url), T(lang, "Mail_Reset_Note"));

    public static MailLetter PasswordWasChanged(string lang, DateTimeOffset when, string forgotUrl) =>
        MailComposer.Letter(lang, T(lang, "Mail_PwChanged_Subject"), T(lang, "Mail_PwChanged_Subject"),
            [T(lang, "Mail_PwChanged_P1", MailText.BerlinTime(when)), T(lang, "Mail_PwChanged_P2")],
            new MailButton(T(lang, "Mail_PwChanged_Button"), forgotUrl));

    public static MailLetter NewEmail(string lang, string url) =>
        MailComposer.Letter(lang, T(lang, "Mail_NewEmail_Subject"), T(lang, "Mail_NewEmail_Subject"),
            [T(lang, "Mail_NewEmail_P1")], new MailButton(T(lang, "Mail_NewEmail_Button"), url), T(lang, "Mail_NewEmail_Note"));

    /// <summary>На старый адрес: адрес изменён на <paramref name="newEmail"/> (показывается частично) и «Это был не я».</summary>
    public static MailLetter EmailWasChanged(string lang, string newEmail, DateTimeOffset when, string revertUrl) =>
        MailComposer.Letter(lang, T(lang, "Mail_EmailChanged_Subject"), T(lang, "Mail_EmailChanged_Subject"),
            [T(lang, "Mail_EmailChanged_P1", MaskEmail(newEmail), MailText.BerlinTime(when)), T(lang, "Mail_EmailChanged_P2")],
            new MailButton(T(lang, "Mail_EmailChanged_Button"), revertUrl), T(lang, "Mail_EmailChanged_Note"));

    /// <summary>Изменение входа: <paramref name="change"/> — уже переведённая строка «Включён двухфакторный вход.» и т. п.</summary>
    public static MailLetter Security(string lang, string change, DateTimeOffset when, string securityUrl) =>
        MailComposer.Letter(lang, T(lang, "Mail_Security_Subject"), T(lang, "Mail_Security_Subject"),
            [T(lang, "Mail_Security_P1", change, MailText.BerlinTime(when)), T(lang, "Mail_Security_P2")],
            new MailButton(T(lang, "Mail_Security_Button"), securityUrl));

    public static MailLetter Deleted(string lang, DateTimeOffset when) =>
        MailComposer.Letter(lang, T(lang, "Mail_Deleted_Subject"), T(lang, "Mail_Deleted_Subject"),
            [T(lang, "Mail_Deleted_P1", MailText.BerlinTime(when)), T(lang, "Mail_Deleted_P2")]);

    /// <summary>Подтверждение получения отзыва (§ 356a Abs. 4 BGB): заголовок и текст — из packages.json (D54).</summary>
    public static MailLetter WithdrawalReceipt(string lang, PackageOffer offer, string text) =>
        MailComposer.Letter(lang, offer.Text(lang, "withdrawTitle"), offer.Text(lang, "withdrawTitle"), [text], note: T(lang, "Mail_Withdrawal_Note"));

    /// <summary>«name@example.de» → «n***e@example.de»: в письме на старый адрес не весь новый адрес.</summary>
    public static string MaskEmail(string email)
    {
        var at = email.LastIndexOf('@');
        if (at <= 0) return "***";
        var local = email[..at];
        var shown = local.Length <= 2 ? local[..1] + "***" : local[0] + "***" + local[^1];
        return shown + email[at..];
    }
}

/// <summary>Собрать письмо и поставить в очередь отправки.</summary>
public sealed class MailOutbox(MailComposer composer, MailQueue queue)
{
    public async Task SendAsync(string to, string kind, MailLetter letter) => queue.Enqueue(await composer.ComposeAsync(to, kind, letter));
}

/// <summary>
/// Письма пакетов через общую почту. Ссылка для входа пока — как раньше, в журнал и на страницу (только Development);
/// вход по ссылке убирается на шаге 3 аккаунтов (решение владельца 10.11.2026).
/// </summary>
public sealed class QueuedPackageMailer(MailOutbox outbox, PackageOffer offer, ILogger<QueuedPackageMailer> logger) : IPackageMailer
{
    public Task SendLoginLinkAsync(string email, string url, CancellationToken ct)
    {
        logger.LogInformation("Разработка, письмо не отправлено. Вход для {Email}: {Url}", email, url);
        return Task.CompletedTask;
    }

    public Task SendWithdrawalReceiptAsync(string email, string lang, string text, CancellationToken ct) =>
        outbox.SendAsync(email, AccountMails.Withdrawal, AccountMails.WithdrawalReceipt(lang, offer, text));
}
