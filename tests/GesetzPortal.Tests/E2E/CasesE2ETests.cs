using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// «Дело» (решения владельца 08.11.2026, Q28, вариант А) на телефоне, с локальной моделью: вопрос → ответ сохранён в деле →
/// первое уточнение бесплатно (видно до отправки) → второе — 1 ответ из пакета (видно до отправки) → «Удалить дело» с
/// подтверждением «Удалить? Это нельзя отменить.» → дела нет.
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class CasesE2ETests(SiteFixture site)
{
    private string Url(string path) => site.BaseUrl + path;

    private static async Task ShotAsync(IPage page, string name)
    {
        // GESETZPORTAL_SHOTS=<папка> — снимки для владельца
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_SHOTS") is { Length: > 0 } dir)
        {
            Directory.CreateDirectory(dir);
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, name + ".png"), FullPage = true });
        }
    }

    [E2EFact]
    public async Task Question_becomes_a_case_follow_up_price_is_shown_and_the_case_can_be_deleted()
    {
        var email = $"e2e-case-{Guid.NewGuid():N}@example.de";
        Guid? accountId = null;
        try
        {
            var page = await site.PhoneAsync();
            page.SetDefaultTimeout(180_000);   // ответ локальной модели — до пары минут
            var console = new List<string>();
            page.Console += (_, m) => { if (m.Type is "error" or "warning") console.Add(m.Text); };
            page.PageError += (_, e) => console.Add("pageerror: " + e);

            // Вход по ссылке (письмо — в память проверки)
            await page.GotoAsync(Url("/ru/konto/anmelden"));
            await page.FillAsync("#email", email);
            await page.ClickAsync(".package-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("gesendet=1"));
            Assert.True(site.Mail.LoginLinks.TryGetValue(email, out var link));
            await page.GotoAsync(link!);
            await page.ClickAsync("form[action*='/konto-aktion/anmelden/'] button");
            await page.WaitForURLAsync(new Regex("/ru/konto"));
            accountId = await site.AccountIdAsync(email);

            // Вопрос → ответ → «Сохранено как дело № 1»
            await page.GotoAsync(Url("/ru/frage"));
            await page.FillAsync("#question", "Может ли арендодатель расторгнуть договор аренды квартиры, если она нужна ему самому?");
            await page.ClickAsync(".question-form button[type=submit]");
            // Пока ответ готовится — этапы (замечание владельца 09.11.2026, п. 2)
            await Assertions.Expect(page.Locator(".answer-steps")).ToBeVisibleAsync(new() { Timeout = 30_000 });
            // Под ответом — «Задать уточняющий вопрос» (п. 3): вошёл — ответ уже дело
            var saved = page.Locator(".follow-up-block a.button");
            await Assertions.Expect(saved).ToBeVisibleAsync(new() { Timeout = 180_000 });
            await Assertions.Expect(page.Locator(".follow-up-block")).ToContainTextAsync("дело № 1");
            await saved.ClickAsync();
            await page.WaitForURLAsync(new Regex("/ru/konto/fragen/[0-9a-f]{32}#nachfrage$"));

            await Assertions.Expect(page.Locator(".case-section")).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator(".case-ask__price")).ToContainTextAsync("бесплатно");
            await ShotAsync(page, "ru-360-delo-1");

            // Первое уточнение — бесплатно
            await page.FillAsync("#follow-up", "А если я живу в этой квартире больше десяти лет?");
            await page.ClickAsync(".case-ask button[type=submit]");
            try
            {
                await Assertions.Expect(page.Locator(".case-section")).ToHaveCountAsync(2, new() { Timeout = 180_000 });
            }
            catch (PlaywrightException)
            {
                // Что показала страница вместо второго раздела — в сообщение об ошибке
                if (Environment.GetEnvironmentVariable("GESETZPORTAL_E2E_LOG") is { Length: > 0 } log)
                    await File.WriteAllTextAsync(log + ".html", await page.ContentAsync());
                throw new Xunit.Sdk.XunitException("Уточнение не добавилось. Страница: " +
                    string.Join(" | ", await page.Locator(".answer-message, .answer-working, .case-ask__price, .dev-error").AllInnerTextsAsync())
                    + " || Консоль: " + string.Join(" | ", console));
            }
            await Assertions.Expect(page.Locator(".case-section").Nth(1)).ToContainTextAsync("Уточнение 1");
            // Следующее — из пакета, и это видно до отправки
            await Assertions.Expect(page.Locator(".case-ask__price")).ToContainTextAsync("спишется 1 ответ из пакета");
            await ShotAsync(page, "ru-360-delo-2-utochnenie");

            // «Мои вопросы» — дело в списке
            await page.GotoAsync(Url("/ru/konto/fragen"));
            await Assertions.Expect(page.Locator(".cases li")).ToHaveCountAsync(1);
            await ShotAsync(page, "ru-360-moi-voprosy");
            await page.Locator(".cases a").ClickAsync();

            // Удалить — с подтверждением, сразу и без восстановления
            await page.Locator(".case-meta a[href$='/loeschen']").ClickAsync();
            await Assertions.Expect(page.Locator(".answer-message")).ToContainTextAsync("Удалить? Это нельзя отменить.");
            await ShotAsync(page, "ru-360-udalit");
            await page.ClickAsync("form[action*='/konto-aktion/fall-loeschen/'] button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto/fragen\\?geloescht=1$"));
            await Assertions.Expect(page.Locator(".cases li")).ToHaveCountAsync(0);
        }
        finally
        {
            if (accountId is { } id) await site.DeleteTestAccountAsync(id);
            await site.DeleteTestLoginLinksAsync(email);
        }
    }

    /// <summary>
    /// Не вошёл (замечание владельца 09.11.2026, п. 3): Enter в платном поле не отправляет; под ответом — «Задать уточняющий
    /// вопрос» с «Войти»; после входа — тот же ответ, уже сохранённый делом, у формы уточнения. Ссылка срабатывает один раз.
    /// </summary>
    [E2EFact]
    public async Task Anonymous_answer_is_saved_as_a_case_after_login()
    {
        var email = $"e2e-anon-{Guid.NewGuid():N}@example.de";
        Guid? accountId = null;
        var needCredits = site.Packages.QuestionsNeedCredits;
        site.Packages.QuestionsNeedCredits = false;   // как на локальном сайте: вопрос без пакета
        try
        {
            var page = await site.PhoneAsync();
            page.SetDefaultTimeout(180_000);
            await page.GotoAsync(Url("/ru/frage"));
            var question = page.Locator("#question");
            await question.FillAsync("Может ли арендодатель расторгнуть договор аренды квартиры, если она нужна ему самому?");
            // Платное действие — только кнопкой: Enter переносит строку
            await question.PressAsync("Enter");
            Assert.Contains('\n', await question.InputValueAsync());
            await Assertions.Expect(page.Locator(".answer-steps")).ToHaveCountAsync(0);

            await page.ClickAsync(".question-form button[type=submit]");
            await Assertions.Expect(page.Locator(".answer-steps")).ToBeVisibleAsync(new() { Timeout = 30_000 });
            var login = page.Locator(".follow-up-block a.button");
            await Assertions.Expect(login).ToBeVisibleAsync(new() { Timeout = 180_000 });
            await Assertions.Expect(page.Locator(".follow-up-block")).ToContainTextAsync("войдите — ответ сохранится как дело");
            // Куда ведёт возврат после входа — «сохранить этот ответ делом»
            var href = await login.GetAttributeAsync("href") ?? "";
            var claim = Url(Uri.UnescapeDataString(href[(href.IndexOf("zurueck=", StringComparison.Ordinal) + "zurueck=".Length)..]));
            Assert.Matches("/ru/konto/fragen/uebernehmen/[A-Za-z0-9_-]{12}$", claim);
            await ShotAsync(page, "ru-360-utochnenie-bez-vhoda");
            await login.ClickAsync();

            // Вход по ссылке из письма — и сразу к делу
            await page.WaitForURLAsync(new Regex("/ru/konto/anmelden"));
            await page.FillAsync("#email", email);
            await page.ClickAsync(".package-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("gesendet=1"));
            Assert.True(site.Mail.LoginLinks.TryGetValue(email, out var link));
            await page.GotoAsync(link!);
            await page.ClickAsync("form[action*='/konto-aktion/anmelden/'] button");
            await page.WaitForURLAsync(new Regex("/ru/konto/fragen/[0-9a-f]{32}#nachfrage$"));
            accountId = await site.AccountIdAsync(email);
            await Assertions.Expect(page.Locator(".case-section")).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator("#nachfrage #follow-up")).ToBeVisibleAsync();

            // Повторно та же ссылка дело не создаёт
            await page.GotoAsync(claim);
            await page.WaitForURLAsync(new Regex("/ru/konto/fragen\\?abgelaufen=1$"));
            await Assertions.Expect(page.Locator(".cases li")).ToHaveCountAsync(1);
        }
        finally
        {
            site.Packages.QuestionsNeedCredits = needCredits;
            if (accountId is { } id) await site.DeleteTestAccountAsync(id);
            await site.DeleteTestLoginLinksAsync(email);
        }
    }

    [E2EFact]
    public async Task Someone_elses_case_is_not_shown()
    {
        var page = await site.PhoneAsync();
        // Без входа — ко входу; чужой номер дела после входа — «такого дела нет» (проверено в CaseStoreTests)
        await page.GotoAsync(Url($"/ru/konto/fragen/{Guid.NewGuid():N}"));
        await page.WaitForURLAsync(new Regex("/ru/konto/anmelden"));
    }
}
