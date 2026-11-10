using System.Text.RegularExpressions;
using GesetzPortal.Infrastructure.Packages;
using GesetzPortal.Web.Mail;
using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// Аккаунты (D73) в браузере на ширине телефона: регистрация с подтверждением адреса, повторная регистрация не выдаёт
/// адрес, неудачный вход — одна фраза для всего, блокировка после 5 попыток, сброс пароля по письму, «Запомнить меня»,
/// вход с неподтверждённым адресом. Письма — в память проверки (SiteFixture.Mail).
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class AccountsE2ETests(SiteFixture site)
{
    private string Url(string path) => site.BaseUrl + path;

    private static async Task ShotAsync(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_SHOTS") is { Length: > 0 } dir)
        {
            Directory.CreateDirectory(dir);
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, name + ".png"), FullPage = true });
        }
    }

    private async Task LoginAsync(IPage page, string email, string password, bool remember = false)
    {
        await page.GotoAsync(Url("/ru/konto/anmelden"));
        await page.FillAsync("#email", email);
        await page.FillAsync("#password", password);
        if (remember) await page.CheckAsync("#remember");
        await page.ClickAsync(".account-form button[type=submit]");
        await page.WaitForLoadStateAsync();
    }

    private async Task LogoutAsync(IPage page)
    {
        await page.GotoAsync(Url("/ru/konto"));
        await page.ClickAsync("form[action$='/konto-aktion/abmelden'] button");
        await page.WaitForURLAsync(new Regex("/ru$"));
    }

    [E2EFact]
    public async Task Register_confirm_login_lockout_and_reset_password()
    {
        var email = $"e2e-acc-{Guid.NewGuid():N}@example.de";
        try
        {
            var page = await site.PhoneAsync();

            // Регистрация: частый пароль не принимается, адрес остаётся в поле
            await page.GotoAsync(Url("/ru/konto/registrieren"));
            await ShotAsync(page, "ru-360-registracija");
            await page.FillAsync("#email", email);
            await page.FillAsync("#password", "passwort123");
            await page.ClickAsync(".account-form button[type=submit]");
            await Assertions.Expect(page.Locator(".form-error")).ToContainTextAsync("очень распространён");
            await Assertions.Expect(page.Locator("#email")).ToHaveValueAsync(email);
            await Assertions.Expect(page.Locator("#password")).ToHaveValueAsync("");   // пароль обратно не подставляется
            await page.FillAsync("#password", SiteFixture.TestPassword);
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto/registrieren\\?gesendet=1$"));
            var checkMail = await page.Locator("main").InnerTextAsync();
            await ShotAsync(page, "ru-360-proverte-pochtu");

            // Письмо на русском, ссылка ведёт на страницу с кнопкой (сама ссылка ничего не подтверждает)
            var confirm = await site.Mail.WaitForAsync(email, AccountMails.ConfirmEmail);
            Assert.Equal("Подтвердите адрес e-mail", confirm.Subject);
            Assert.Equal("ru", confirm.Language);
            await page.GotoAsync(await site.Mail.LinkAsync(email, AccountMails.ConfirmEmail));
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Подтверждение адреса");
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto\\?bestaetigt=1$"));
            await Assertions.Expect(page.Locator(".answer-message").First).ToContainTextAsync("Адрес подтверждён");
            await Assertions.Expect(page.Locator(".account-balance strong")).ToHaveTextAsync(PackageOffer.Load().FreeCreditsOnSignup.ToString());
            await Assertions.Expect(page.Locator(".header-account")).ToHaveAttributeAsync("href", "/ru/konto");

            // Повторная регистрация того же адреса — та же страница; владельцу адреса — «уже зарегистрирован»
            await LogoutAsync(page);
            await page.GotoAsync(Url("/ru/konto/registrieren"));
            await page.FillAsync("#email", email);
            await page.FillAsync("#password", "Ganz-anderes-Passwort-7");
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("gesendet=1$"));
            Assert.Equal(checkMail, await page.Locator("main").InnerTextAsync());
            await site.Mail.WaitForAsync(email, AccountMails.AlreadyRegistered);
            Assert.Equal(1, site.Mail.Count(email, AccountMails.ConfirmEmail));

            // Неверный пароль и неизвестный адрес — одна и та же фраза
            await LoginAsync(page, email, "Falsches-Passwort-99");
            var failed = await page.Locator(".form-error").InnerTextAsync();
            Assert.Contains("Неверный e-mail или пароль", failed);
            await ShotAsync(page, "ru-360-vhod-oshibka");
            await LoginAsync(page, $"nobody-{Guid.NewGuid():N}@example.de", "Falsches-Passwort-99");
            Assert.Equal(failed, await page.Locator(".form-error").InnerTextAsync());

            // Ещё 4 неудачи (всего 5) — блокировка: даже верный пароль не пускает, фраза та же
            for (var i = 0; i < 4; i++) await LoginAsync(page, email, "Falsches-Passwort-99");
            await LoginAsync(page, email, SiteFixture.TestPassword);
            Assert.Equal(failed, await page.Locator(".form-error").InnerTextAsync());

            // «Забыли пароль»: ответ один для любого адреса; ссылка из письма; новый пароль снимает блокировку
            await page.GotoAsync(Url("/ru/konto/passwort-vergessen"));
            await page.FillAsync("#email", email);
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("gesendet=1$"));
            var forgotDone = await page.Locator("main").InnerTextAsync();
            await page.GotoAsync(Url("/ru/konto/passwort-vergessen"));
            await page.FillAsync("#email", $"nobody-{Guid.NewGuid():N}@example.de");
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("gesendet=1$"));
            Assert.Equal(forgotDone, await page.Locator("main").InnerTextAsync());

            var reset = await site.Mail.LinkAsync(email, AccountMails.PasswordReset);
            await page.GotoAsync(reset);
            await ShotAsync(page, "ru-360-novyj-parol");
            const string newPassword = "Kastanienallee-Herbst-17";
            await page.FillAsync("#password", newPassword);
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto/anmelden\\?passwort=neu$"));
            await site.Mail.WaitForAsync(email, AccountMails.PasswordChanged);
            // Ссылка второй раз не работает
            await page.GotoAsync(reset);
            await page.FillAsync("#password", "Noch-ein-anderes-Passwort-5");
            await page.ClickAsync(".account-form button[type=submit]");
            await Assertions.Expect(page.Locator(".form-error")).ToContainTextAsync("Ссылка недействительна");

            // Старый пароль — нет; новый — да; «Запомнить меня» — cookie на 30 дней, без него — до закрытия браузера
            await LoginAsync(page, email, SiteFixture.TestPassword);
            Assert.Equal(failed, await page.Locator(".form-error").InnerTextAsync());
            await LoginAsync(page, email, newPassword);
            await page.WaitForURLAsync(new Regex("/ru/konto$"));
            Assert.True((await page.Context.CookiesAsync()).Single(c => c.Name == "gp_konto").Expires < 0, "без «Запомнить меня» — cookie до закрытия браузера");
            await LogoutAsync(page);
            await LoginAsync(page, email, newPassword, remember: true);
            await page.WaitForURLAsync(new Regex("/ru/konto$"));
            var cookie = (await page.Context.CookiesAsync()).Single(c => c.Name == "gp_konto");
            Assert.InRange(DateTimeOffset.FromUnixTimeSeconds((long)cookie.Expires) - DateTimeOffset.UtcNow, TimeSpan.FromDays(29), TimeSpan.FromDays(31));
            Assert.True(cookie.HttpOnly);
            await ShotAsync(page, "ru-360-akkaunt");
        }
        finally
        {
            await site.DeleteTestAccountAsync(email);
        }
    }

    [E2EFact]
    public async Task Unconfirmed_address_is_mentioned_only_with_the_right_password()
    {
        var email = $"e2e-unc-{Guid.NewGuid():N}@example.de";
        try
        {
            var page = await site.PhoneAsync();
            await page.GotoAsync(Url("/ru/konto/registrieren"));
            await page.FillAsync("#email", email);
            await page.FillAsync("#password", SiteFixture.TestPassword);
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("gesendet=1$"));
            await site.Mail.WaitForAsync(email, AccountMails.ConfirmEmail);

            await LoginAsync(page, email, "Falsches-Passwort-99");
            await Assertions.Expect(page.Locator(".form-error")).ToContainTextAsync("Неверный e-mail или пароль");
            await LoginAsync(page, email, SiteFixture.TestPassword);
            await Assertions.Expect(page.Locator(".answer-message")).ToContainTextAsync("Адрес ещё не подтверждён");
            await site.Mail.WaitForAsync(email, AccountMails.ConfirmEmail, count: 2);

            // Второе письмо тоже подтверждает адрес
            await site.ConfirmAsync(page, email);
            await page.WaitForURLAsync(new Regex("/ru/konto\\?bestaetigt=1$"));
        }
        finally
        {
            await site.DeleteTestAccountAsync(email);
        }
    }
}
