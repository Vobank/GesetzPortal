using System.Net;
using System.Text;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure.Packages;

namespace GesetzPortal.Web.Mail;

/// <summary>
/// Просмотр всех писем с примерными данными — только у себя (Development; аккаунты, шаг 1). Для проверки вёрстки
/// и переводов и для снимков владельцу. Ничего не отправляет.
/// </summary>
public static class MailPreview
{
    private const string Site = "http://localhost:5161";

    public static void Map(WebApplication app)
    {
        app.MapGet("/dev/briefe", () =>
        {
            var html = new StringBuilder("<!doctype html><meta charset=utf-8><title>Письма</title><body style=\"font-family:Arial;padding:16px\"><h1>Письма аккаунта</h1>");
            foreach (var kind in AccountMails.Kinds)
            {
                html.Append($"<p><b>{kind}</b>: ");
                foreach (var lang in SupportedLanguages.All)
                    html.Append($"<a href=\"/dev/briefe/{lang.Code}/{kind}\">{lang.Code}</a> ");
                html.Append($" · <a href=\"/dev/briefe/ru/{kind}.txt\">текст ru</a></p>");
            }
            return Results.Content(html.ToString(), "text/html; charset=utf-8");
        });

        app.MapGet("/dev/briefe/{lang}/{kind}", async (string lang, string kind, MailComposer composer, PackageOffer offer, HttpContext context) =>
        {
            // Стили письма — в самих тегах (так нужно почтовым программам); политика сайта их запрещает — здесь разрешены
            context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; frame-ancestors 'none'";
            var text = kind.EndsWith(".txt", StringComparison.Ordinal);
            if (text) kind = kind[..^4];
            if (!SupportedLanguages.IsSupported(lang) || Sample(lang, kind, offer) is not { } letter) return Results.NotFound();
            var mail = await composer.ComposeAsync("leser@example.de", kind, letter);
            return text
                ? Results.Content($"Betreff: {mail.Subject}\n\n{mail.Text}", "text/plain; charset=utf-8")
                : Results.Content(mail.Html, "text/html; charset=utf-8");
        });
    }

    /// <summary>Письмо вида <paramref name="kind"/> с примерными ссылками и временем.</summary>
    public static MailLetter? Sample(string lang, string kind, PackageOffer offer)
    {
        var now = DateTimeOffset.UtcNow;
        var token = WebUtility.UrlEncode("CfDJ8Beispiel-Token");
        return kind switch
        {
            AccountMails.ConfirmEmail => AccountMails.Confirm(lang, $"{Site}/{lang}/konto/bestaetigen?id=0&code={token}"),
            AccountMails.AlreadyRegistered => AccountMails.Exists(lang, $"{Site}/{lang}/konto/anmelden"),
            AccountMails.PasswordReset => AccountMails.Reset(lang, $"{Site}/{lang}/konto/passwort-neu?id=0&code={token}"),
            AccountMails.PasswordChanged => AccountMails.PasswordWasChanged(lang, now, $"{Site}/{lang}/konto/passwort-vergessen"),
            AccountMails.ConfirmNewEmail => AccountMails.NewEmail(lang, $"{Site}/{lang}/konto/email-bestaetigen?id=0&code={token}"),
            AccountMails.EmailChanged => AccountMails.EmailWasChanged(lang, "neue.adresse@example.de", now, $"{Site}/{lang}/konto/email-zuruecknehmen?id=0&code={token}"),
            AccountMails.SecurityChanged => AccountMails.Security(lang, MailText.Get(lang, "Mail_Security_PasskeyAdded", "iPhone"), now, $"{Site}/{lang}/konto/sicherheit"),
            AccountMails.AccountDeleted => AccountMails.Deleted(lang, now),
            AccountMails.Withdrawal => AccountMails.WithdrawalReceipt(lang, offer,
                "Widerruf: Maria Muster, Vertrag 0f8c… (Paket „Klein“). Eingegangen am 10.11.2026, 14:05 von leser@example.de; nicht genutzte Auskünfte: 4; Erstattung: 8,00 €."),
            _ => null,
        };
    }
}
