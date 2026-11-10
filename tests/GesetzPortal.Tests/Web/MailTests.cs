using System.Net.Http.Json;
using System.Text.Json;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure.Mail;
using GesetzPortal.Infrastructure.Packages;
using GesetzPortal.Web.Mail;
using Microsoft.Extensions.Logging.Abstractions;

namespace GesetzPortal.Tests.Web;

/// <summary>Письма аккаунта (шаг 1, 10.11.2026): шаблон, 12 языков, простой текст, Mailpit.</summary>
public class MailTests
{
    private static MailComposer Composer() => new(NullLoggerFactory.Instance);

    public static TheoryData<string, string> AllLetters()
    {
        var data = new TheoryData<string, string>();
        foreach (var lang in SupportedLanguages.All)
            foreach (var kind in AccountMails.Kinds)
                data.Add(lang.Code, kind);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllLetters))]
    public async Task Every_letter_is_built_in_every_language(string lang, string kind)
    {
        var letter = MailPreview.Sample(lang, kind, PackageOffer.Load());
        Assert.NotNull(letter);
        var mail = await Composer().ComposeAsync("leser@example.de", kind, letter);

        Assert.False(string.IsNullOrWhiteSpace(mail.Subject));
        Assert.Contains($"<html lang=\"{lang}\"", mail.Html);
        Assert.Contains(Html(letter.Heading), mail.Html);
        Assert.Contains(letter.Footer, mail.Text);
        // Кнопка — и ссылкой текстом (в HTML и в простом тексте)
        if (letter.Button is { } button)
        {
            Assert.Contains($"href=\"{Html(button.Url)}\"", mail.Html);
            Assert.Contains(button.Url, mail.Text);
        }
        // Ни картинок, ни внешних стилей и скриптов — письмо не «звонит домой»
        Assert.DoesNotContain("<img", mail.Html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<script", mail.Html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<link", mail.Html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{0}", mail.Text);
    }

    private static string Html(string text) =>
        System.Text.Encodings.Web.HtmlEncoder.Create(System.Text.Unicode.UnicodeRanges.All).Encode(text);

    [Fact]
    public async Task Text_is_escaped_in_html()
    {
        var letter = MailComposer.Letter("ru", "Тема", "<b>Заголовок</b>", ["a < b & c"]);
        var mail = await Composer().ComposeAsync("x@example.de", "test", letter);
        Assert.Contains("&lt;b&gt;Заголовок&lt;/b&gt;", mail.Html);
        Assert.Contains("a &lt; b &amp; c", mail.Html);
    }

    [Theory]
    [InlineData("name@example.de", "n***e@example.de")]
    [InlineData("ab@example.de", "a***@example.de")]
    [InlineData("a@example.de", "a***@example.de")]
    public void New_address_is_masked_in_the_letter_to_the_old_one(string email, string masked) =>
        Assert.Equal(masked, AccountMails.MaskEmail(email));

    /// <summary>Настоящая отправка в Mailpit (docker compose up -d): письмо приходит с HTML и текстом.</summary>
    [GesetzPortal.Tests.E2E.E2EFact]
    public async Task Smtp_sender_delivers_to_mailpit()
    {
        var to = $"mailtest-{Guid.NewGuid():N}@example.de";
        var letter = AccountMails.Reset("de", "http://localhost:5161/de/konto/passwort-neu?code=x");
        var mail = await Composer().ComposeAsync(to, AccountMails.PasswordReset, letter);
        await new SmtpMailSender(new MailOptions { Host = "localhost", Port = 1025 }, NullLogger<SmtpMailSender>.Instance)
            .SendAsync(mail, CancellationToken.None);

        using var http = new HttpClient { BaseAddress = new Uri("http://localhost:8025") };
        var found = await http.GetFromJsonAsync<JsonElement>($"/api/v1/search?query={Uri.EscapeDataString("to:" + to)}");
        var id = found.GetProperty("messages")[0].GetProperty("ID").GetString();
        var message = await http.GetFromJsonAsync<JsonElement>($"/api/v1/message/{id}");
        Assert.Equal("Passwort zurücksetzen", message.GetProperty("Subject").GetString());
        Assert.Contains("passwort-neu", message.GetProperty("Text").GetString());
        Assert.Contains("GesetzPortal", message.GetProperty("HTML").GetString());
        await http.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/v1/messages") { Content = JsonContent.Create(new { IDs = new[] { id } }) });
    }
}
