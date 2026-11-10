using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace GesetzPortal.Infrastructure.Mail;

/// <summary>
/// Почта сайта (аккаунты, шаг 1, 10.11.2026). Только служебные письма (подтверждение адреса, сброс пароля, уведомления
/// безопасности, отзыв договора) — рассылок нет. В разработке письма ловит Mailpit в Docker (docker-compose.yml): они
/// никуда не уходят, их видно на http://localhost:8025. Настоящий почтовый сервис — позже, вместе с доменом.
/// </summary>
public sealed class MailOptions
{
    public const string Section = "Mail";

    /// <summary>SMTP-сервер; пусто — письма не отправляются, в журнал пишется только кому и тема (без ссылок).</summary>
    public string? Host { get; set; }

    public int Port { get; set; } = 25;

    /// <summary>Шифрование соединения: для Mailpit — нет; для настоящего сервиса — StartTls.</summary>
    public bool UseStartTls { get; set; }

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string From { get; set; } = "noreply@gesetzportal.invalid";

    public string FromName { get; set; } = "GesetzPortal";
}

/// <summary>Готовое письмо: тема, HTML и та же суть простым текстом (для почтовых программ без HTML).</summary>
public sealed record OutgoingMail(string To, string Subject, string Html, string Text, string Language)
{
    /// <summary>Вид письма для журнала и проверок: "confirm-email", "password-reset"…</summary>
    public string Kind { get; init; } = "";
}

public interface IMailSender
{
    Task SendAsync(OutgoingMail mail, CancellationToken ct);
}

/// <summary>Отправка по SMTP (MailKit, лицензия MIT).</summary>
public sealed class SmtpMailSender(MailOptions options, ILogger<SmtpMailSender> logger) : IMailSender
{
    public async Task SendAsync(OutgoingMail mail, CancellationToken ct)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(options.FromName, options.From));
        message.To.Add(MailboxAddress.Parse(mail.To));
        message.Subject = mail.Subject;
        message.Headers.Add("Content-Language", mail.Language);
        // Служебное письмо, не рассылка: автоответчики не отвечают (RFC 3834)
        message.Headers.Add("Auto-Submitted", "auto-generated");
        message.Body = new BodyBuilder { HtmlBody = mail.Html, TextBody = mail.Text }.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(options.Host ?? throw new InvalidOperationException("Mail:Host не задан"), options.Port, options.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, ct);
        if (options.UserName is { Length: > 0 } user) await client.AuthenticateAsync(user, options.Password ?? "", ct);
        await client.SendAsync(new MailKit.SendRequest(message), ct);
        await client.DisconnectAsync(true, ct);
        logger.LogInformation("Письмо «{Kind}» отправлено", mail.Kind);
    }
}

/// <summary>
/// Почтового сервера нет (так на запущенном сайте, где аккаунты выключены): письмо не отправляется, в журнал — только вид
/// письма, без адреса и ссылок (ссылка из письма в журнале — это ключ от чужого аккаунта).
/// </summary>
public sealed class LogOnlyMailSender(ILogger<LogOnlyMailSender> logger) : IMailSender
{
    public Task SendAsync(OutgoingMail mail, CancellationToken ct)
    {
        logger.LogWarning("Почтовый сервер не настроен (Mail:Host): письмо «{Kind}» не отправлено", mail.Kind);
        return Task.CompletedTask;
    }
}
