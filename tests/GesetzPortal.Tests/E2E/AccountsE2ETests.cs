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
            await Assertions.Expect(page.Locator(".form-error:visible")).ToContainTextAsync("очень распространён");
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
            var failed = await page.Locator(".form-error:visible").InnerTextAsync();
            Assert.Contains("Неверный e-mail или пароль", failed);
            await ShotAsync(page, "ru-360-vhod-oshibka");
            await LoginAsync(page, $"nobody-{Guid.NewGuid():N}@example.de", "Falsches-Passwort-99");
            Assert.Equal(failed, await page.Locator(".form-error:visible").InnerTextAsync());

            // Ещё 4 неудачи (всего 5) — блокировка: даже верный пароль не пускает, фраза та же
            for (var i = 0; i < 4; i++) await LoginAsync(page, email, "Falsches-Passwort-99");
            await LoginAsync(page, email, SiteFixture.TestPassword);
            Assert.Equal(failed, await page.Locator(".form-error:visible").InnerTextAsync());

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
            await Assertions.Expect(page.Locator(".form-error:visible")).ToContainTextAsync("Ссылка недействительна");

            // Старый пароль — нет; новый — да; «Запомнить меня» — cookie на 30 дней, без него — до закрытия браузера
            await LoginAsync(page, email, SiteFixture.TestPassword);
            Assert.Equal(failed, await page.Locator(".form-error:visible").InnerTextAsync());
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
            await Assertions.Expect(page.Locator(".form-error:visible")).ToContainTextAsync("Неверный e-mail или пароль");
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

    [E2EFact]
    public async Task Change_password_sign_out_everywhere_language_and_email_with_revert()
    {
        var email = $"e2e-chg-{Guid.NewGuid():N}@example.de";
        var other = $"e2e-oth-{Guid.NewGuid():N}@example.de";
        var newEmail = $"e2e-new-{Guid.NewGuid():N}@example.de";
        try
        {
            var page = await site.PhoneAsync();
            var second = await site.PhoneAsync();   // другое устройство
            await site.SignUpAsync(second, other);   // аккаунт с «занятым» адресом
            await site.SignUpAsync(page, email);
            await LoginAsync(second, email, SiteFixture.TestPassword);
            await second.WaitForURLAsync(new Regex("/ru/konto$"));

            // Смена пароля: неверный текущий — ошибка; верный — письмо, другое устройство выходит, это остаётся
            await page.GotoAsync(Url("/ru/konto/sicherheit"));
            await ShotAsync(page, "ru-360-bezopasnost");
            await page.FillAsync("#current", "Falsches-Passwort-99");
            await page.FillAsync("#password", "Kastanienallee-Herbst-17");
            await page.Locator("section[aria-labelledby=password-title] button[type=submit]").ClickAsync();
            await Assertions.Expect(page.Locator(".form-error:visible")).ToContainTextAsync("Текущий пароль неверный");
            await page.FillAsync("#current", SiteFixture.TestPassword);
            await page.FillAsync("#password", "Kastanienallee-Herbst-17");
            await page.Locator("section[aria-labelledby=password-title] button[type=submit]").ClickAsync();
            await page.WaitForURLAsync(new Regex("/ru/konto/sicherheit[?]passwort=neu$"));
            await site.Mail.WaitForAsync(email, AccountMails.PasswordChanged);
            await second.GotoAsync(Url("/ru/konto"));
            await second.WaitForURLAsync(new Regex("/ru/konto/anmelden"));
            await page.GotoAsync(Url("/ru/konto"));
            await page.WaitForURLAsync(new Regex("/ru/konto$"));

            // Язык писем и сайта
            await page.SelectOptionAsync("#language", "de");
            await page.ClickAsync(".account-language button[type=submit]");
            await page.WaitForURLAsync(new Regex("/de/konto[?]sprache=1$"));
            await Assertions.Expect(page.Locator("#language")).ToHaveValueAsync("de");
            await page.SelectOptionAsync("#language", "ru");
            await page.ClickAsync(".account-language button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto[?]sprache=1$"));
            await ShotAsync(page, "ru-360-akkaunt-dannye");

            // Смена e-mail на занятый адрес — ответ тот же, письма нет
            await page.GotoAsync(Url("/ru/konto/email"));
            await page.FillAsync("#email", other);
            await page.FillAsync("#current", "Kastanienallee-Herbst-17");
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto/email[?]gesendet=1$"));
            var sentText = await page.Locator("main").InnerTextAsync();
            await Task.Delay(500);
            Assert.Equal(0, site.Mail.Count(other, AccountMails.ConfirmNewEmail));

            // Свободный адрес — то же сообщение и письмо на новый адрес
            await page.GotoAsync(Url("/ru/konto/email"));
            await page.FillAsync("#email", newEmail);
            await page.FillAsync("#current", "Kastanienallee-Herbst-17");
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto/email[?]gesendet=1$"));
            Assert.Equal(sentText, await page.Locator("main").InnerTextAsync());
            await page.GotoAsync(await site.Mail.LinkAsync(newEmail, AccountMails.ConfirmNewEmail));
            await Assertions.Expect(page.Locator(".lede")).ToContainTextAsync(newEmail);
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto[?]email=neu$"));
            await Assertions.Expect(page.Locator(".account-data")).ToContainTextAsync(newEmail);

            // На прежний адрес — уведомление с частью нового адреса и «Это был не я»
            var notice = await site.Mail.WaitForAsync(email, AccountMails.EmailChanged);
            Assert.DoesNotContain(newEmail, notice.Text);
            Assert.Contains("Это был не я", notice.Text);
            var revert = await site.Mail.LinkAsync(email, AccountMails.EmailChanged);

            // «Это был не я» (другое устройство): адрес возвращён, вход везде закрыт, пароль сброшен → новый пароль
            await second.GotoAsync(revert);
            await ShotAsync(second, "ru-360-eto-byl-ne-ja");
            await second.ClickAsync(".account-form button[type=submit]");
            await second.WaitForURLAsync(new Regex("/ru/konto/passwort-neu[?].*zurueckgenommen=1$"));
            await Assertions.Expect(second.Locator(".answer-message")).ToContainTextAsync("Смена адреса отменена");
            await page.GotoAsync(Url("/ru/konto"));
            await page.WaitForURLAsync(new Regex("/ru/konto/anmelden"));
            await LoginAsync(page, newEmail, "Kastanienallee-Herbst-17");
            await Assertions.Expect(page.Locator(".form-error:visible")).ToBeVisibleAsync();
            await LoginAsync(page, email, "Kastanienallee-Herbst-17");
            await Assertions.Expect(page.Locator(".form-error:visible")).ToBeVisibleAsync();   // пароль сброшен
            await second.FillAsync("#password", "Rosenhecke-Winterabend-8");
            await second.ClickAsync(".account-form button[type=submit]");
            await second.WaitForURLAsync(new Regex("/ru/konto/anmelden[?]passwort=neu$"));
            await LoginAsync(second, email, "Rosenhecke-Winterabend-8");
            await second.WaitForURLAsync(new Regex("/ru/konto$"));
            // Ссылка второй раз не работает
            await page.GotoAsync(revert);
            await Assertions.Expect(page.Locator(".form-error:visible")).ToContainTextAsync("Ссылка недействительна");

            // «Выйти на всех устройствах»
            await second.GotoAsync(Url("/ru/konto/sicherheit"));
            await second.Locator("section[aria-labelledby=everywhere-title] button[type=submit]").ClickAsync();
            await second.WaitForURLAsync(new Regex("/ru/konto/anmelden[?]ueberall=1$"));
            await second.GotoAsync(Url("/ru/konto"));
            await second.WaitForURLAsync(new Regex("/ru/konto/anmelden"));
        }
        finally
        {
            await site.DeleteTestAccountAsync(email);
            await site.DeleteTestAccountAsync(other);
            await site.DeleteTestAccountAsync(newEmail);
        }
    }

    /// <summary>Код приложения-аутентификатора (TOTP, RFC 6238): ключ Base32, шаг 30 с, 6 цифр.</summary>
    private static string Totp(string base32Key, DateTimeOffset? at = null)
    {
        var key = Base32(base32Key.Replace(" ", "").ToUpperInvariant());
        var counter = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() / 30;
        var data = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(data);
        var hash = System.Security.Cryptography.HMACSHA1.HashData(key, data);
        var offset = hash[^1] & 0x0F;
        var value = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (value % 1_000_000).ToString("D6");
    }

    private static byte[] Base32(string text)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = 0; var buffer = 0; var output = new List<byte>();
        foreach (var c in text.TrimEnd('='))
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c);
            bits += 5;
            if (bits >= 8) { output.Add((byte)(buffer >> (bits - 8))); bits -= 8; }
        }
        return [.. output];
    }

    [E2EFact]
    public async Task Two_factor_sign_in_with_app_code_remembered_device_and_recovery_code()
    {
        var email = $"e2e-2fa-{Guid.NewGuid():N}@example.de";
        try
        {
            var page = await site.PhoneAsync();
            await site.SignUpAsync(page, email);

            // Включить: QR-код и ключ; неверный код — ошибка; верный — 10 резервных кодов и письмо
            await page.GotoAsync(Url("/ru/konto/sicherheit"));
            await page.ClickAsync("a[href='/ru/konto/zwei-faktor-einrichten']");
            await Assertions.Expect(page.Locator(".twofa-qr")).ToBeVisibleAsync();
            await ShotAsync(page, "ru-360-2fa-vkljuchenie");
            var key = await page.Locator(".twofa-key").InnerTextAsync();
            await page.FillAsync("#code", "000000" == Totp(key) ? "111111" : "000000");
            await page.ClickAsync(".account-form button[type=submit]");
            await Assertions.Expect(page.Locator(".form-error:visible")).ToContainTextAsync("Код не подошёл");
            await page.FillAsync("#code", Totp(key));
            await page.ClickAsync(".account-form button[type=submit]");
            var codes = await page.Locator(".recovery-codes__list code").AllInnerTextsAsync();
            Assert.Equal(10, codes.Count);
            await ShotAsync(page, "ru-360-2fa-rezervnye-kody");
            await site.Mail.WaitForAsync(email, AccountMails.SecurityChanged);

            // Вход: пароль → код; неверный код — одна фраза; верный с «не спрашивать 30 дней»
            await LogoutAsync(page);
            await LoginAsync(page, email, SiteFixture.TestPassword);
            await page.WaitForURLAsync(new Regex("/ru/konto/zwei-faktor"));
            await ShotAsync(page, "ru-360-2fa-vhod");
            await page.FillAsync("#code", Totp(key, DateTimeOffset.UtcNow.AddMinutes(-10)));
            await page.ClickAsync(".account-form button[type=submit]");
            await Assertions.Expect(page.Locator(".form-error:visible")).ToContainTextAsync("Код неверный");
            await page.FillAsync("#code", Totp(key));
            await page.CheckAsync("input[name='CodeInput.RememberDevice']");
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto$"));

            // Это устройство запомнено — код не спрашивается
            await LogoutAsync(page);
            await LoginAsync(page, email, SiteFixture.TestPassword);
            await page.WaitForURLAsync(new Regex("/ru/konto$"));

            // Другое устройство: резервный код (один раз)
            var other = await site.PhoneAsync();
            await LoginAsync(other, email, SiteFixture.TestPassword);
            await other.WaitForURLAsync(new Regex("/ru/konto/zwei-faktor"));
            await other.ClickAsync("a[href*='reserve=1']");
            await other.FillAsync("#recovery", codes[0]);
            await other.ClickAsync(".account-form button[type=submit]");
            await other.WaitForURLAsync(new Regex("/ru/konto$"));
            await other.GotoAsync(Url("/ru/konto/sicherheit"));
            await Assertions.Expect(other.Locator("section[aria-labelledby=twofa-title]")).ToContainTextAsync("Осталось резервных кодов: 9");

            // Выключить — с паролем; дальше вход без кода
            await other.FillAsync("#twofa-password", SiteFixture.TestPassword);
            await other.Locator("section[aria-labelledby=twofa-title] form.account-form button[type=submit]").ClickAsync();
            await other.WaitForURLAsync(new Regex("/ru/konto/sicherheit[?]2fa=aus$"));
            await site.Mail.WaitForAsync(email, AccountMails.SecurityChanged, count: 2);
            await LogoutAsync(other);
            await LoginAsync(other, email, SiteFixture.TestPassword);
            await other.WaitForURLAsync(new Regex("/ru/konto$"));
        }
        finally
        {
            await site.DeleteTestAccountAsync(email);
        }
    }

    /// <summary>Виртуальный аутентификатор Chrome (WebAuthn в DevTools): «отпечаток» подтверждается сам.</summary>
    private static async Task AddVirtualAuthenticatorAsync(IPage page)
    {
        var cdp = await page.Context.NewCDPSessionAsync(page);
        await cdp.SendAsync("WebAuthn.enable");
        await cdp.SendAsync("WebAuthn.addVirtualAuthenticator", new Dictionary<string, object>
        {
            ["options"] = new Dictionary<string, object>
            {
                ["protocol"] = "ctap2", ["transport"] = "internal", ["hasResidentKey"] = true,
                ["hasUserVerification"] = true, ["isUserVerified"] = true, ["automaticPresenceSimulation"] = true,
            },
        });
    }

    [E2EFact]
    public async Task Passkey_is_added_used_to_sign_in_and_removed()
    {
        var email = $"e2e-pk-{Guid.NewGuid():N}@example.de";
        try
        {
            var page = await site.PhoneAsync();
            await AddVirtualAuthenticatorAsync(page);
            await site.SignUpAsync(page, email);

            // Добавить ключ доступа с названием
            await page.GotoAsync(Url("/ru/konto/sicherheit"));
            await Assertions.Expect(page.Locator("form[data-passkey=create]")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("[data-passkey-unsupported]")).ToBeHiddenAsync();
            await page.FillAsync("#passkey-name", "Тестовый телефон");
            await page.ClickAsync("form[data-passkey=create] [data-passkey-start]");
            await page.WaitForURLAsync(new Regex("/ru/konto/sicherheit[?]passkey=neu$"));
            await Assertions.Expect(page.Locator(".passkey-list")).ToContainTextAsync("Тестовый телефон");
            await ShotAsync(page, "ru-360-passkeys");
            Assert.Contains("Тестовый телефон", (await site.Mail.WaitForAsync(email, AccountMails.SecurityChanged)).Text);

            // Выйти и войти ключом — без пароля
            await LogoutAsync(page);
            await page.GotoAsync(Url("/ru/konto/anmelden"));
            await Assertions.Expect(page.Locator(".passkey-login")).ToBeVisibleAsync();
            await ShotAsync(page, "ru-360-vhod-passkey");
            await page.ClickAsync(".passkey-login [data-passkey-start]");
            await page.WaitForURLAsync(new Regex("/ru/konto$"));

            // Удалить ключ — письмо; вход этим ключом больше не работает
            await page.GotoAsync(Url("/ru/konto/sicherheit"));
            await page.ClickAsync(".passkey-list button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto/sicherheit[?]passkey=weg$"));
            await site.Mail.WaitForAsync(email, AccountMails.SecurityChanged, count: 2);
            await LogoutAsync(page);
            await page.GotoAsync(Url("/ru/konto/anmelden"));
            await page.ClickAsync(".passkey-login [data-passkey-start]");
            await Assertions.Expect(page.Locator(".passkey-login .form-error:visible")).ToContainTextAsync("Не получилось с ключом доступа");
        }
        finally
        {
            await site.DeleteTestAccountAsync(email);
        }
    }
}
