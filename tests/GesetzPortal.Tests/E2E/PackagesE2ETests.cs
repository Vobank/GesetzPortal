using System.Text.RegularExpressions;
using GesetzPortal.Infrastructure.Packages;
using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// Платные пакеты в браузере на ширине телефона (шаг h, 07.11.2026): пакеты → вход по ссылке из письма → заказ с
/// отметкой согласия и кнопкой «zahlungspflichtig bestellen» → тестовый банк → остаток и квитанция → «Vertrag
/// widerrufen» → удаление аккаунта. Всё, что проверка создала в локальной базе, она же и убирает.
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class PackagesE2ETests(SiteFixture site)
{
    private string Url(string path) => site.BaseUrl + path;

    private static async Task AssertNoHorizontalScrollAsync(IPage page)
    {
        var overflow = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - window.innerWidth");
        Assert.True(overflow <= 1, $"{page.Url}: страница шире экрана на {overflow} px");
    }

    [E2EFact]
    public async Task Buy_a_package_with_the_test_bank_withdraw_and_delete_the_account()
    {
        var offer = PackageOffer.Load();
        var package = offer.Packages[0];
        var email = $"e2e-{Guid.NewGuid():N}@example.de";
        Guid? accountId = null;
        try
        {
            var page = await site.PhoneAsync();
            await page.GotoAsync(Url("/ru/pakete"));
            await Assertions.Expect(page.Locator(".topic-draft")).ToContainTextAsync("Черновик, не проверено");
            await Assertions.Expect(page.Locator(".package")).ToHaveCountAsync(offer.Packages.Count);
            await AssertNoHorizontalScrollAsync(page);

            // Выбор пакета без входа → вход, потом обратно к заказу
            await page.ClickAsync($"a[href='/ru/pakete/bestellen/{package.Code}']");
            await page.WaitForURLAsync(new Regex("/ru/konto/anmelden"));
            await page.FillAsync("#email", email);
            await page.ClickAsync(".package-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("gesendet=1"));
            Assert.True(site.Mail.LoginLinks.TryGetValue(email, out var link), "Ссылка для входа не «отправлена»");
            // Development: та же ссылка прямо на странице (задание 08.11.2026, п. 4; в рабочем режиме — никогда, DevelopmentLoginLinkTests)
            Assert.Equal(link, await page.Locator(".dev-login-link a").GetAttributeAsync("href"));

            await page.GotoAsync(link!);
            await page.ClickAsync("form[action*='/konto-aktion/anmelden/'] button");
            await page.WaitForURLAsync(new Regex($"/ru/pakete/bestellen/{package.Code}$"));
            accountId = await site.AccountIdAsync(email);

            // Заказ: цена с НДС, право отзыва и кнопка по § 312j BGB; без отметки форма не уходит
            await Assertions.Expect(page.Locator(".order-summary")).ToContainTextAsync(offer.Money(package.PriceCents, "ru"));
            await Assertions.Expect(page.Locator(".package-withdrawal")).ToContainTextAsync("Право отзыва");
            var order = page.Locator(".order-button");
            await Assertions.Expect(order).ToContainTextAsync("zahlungspflichtig bestellen");
            await AssertNoHorizontalScrollAsync(page);
            await order.ClickAsync();
            Assert.Matches($"/ru/pakete/bestellen/{package.Code}$", page.Url);
            await page.CheckAsync("input[name=verzicht]");
            await order.ClickAsync();
            await page.WaitForURLAsync(new Regex("/ru/pakete/testbank/"));
            await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Тестовая оплата");
            await page.ClickAsync("form[action$='/bezahlen'] button");

            // Остаток: бесплатные + пакет; квитанция с пометкой тестовой оплаты
            await page.WaitForURLAsync(new Regex("/ru/konto\\?bezahlt="));
            await Assertions.Expect(page.Locator(".account-balance strong")).ToHaveTextAsync((offer.FreeCreditsOnSignup + package.Credits).ToString());
            await AssertNoHorizontalScrollAsync(page);
            await page.ClickAsync("a[href^='/ru/konto/quittung/']");
            await Assertions.Expect(page.Locator(".receipt__test")).ToContainTextAsync("ТЕСТОВАЯ ОПЛАТА");
            await Assertions.Expect(page.Locator(".receipt")).ToContainTextAsync("[Anschrift]");
            await page.GoBackAsync();

            // «Vertrag widerrufen» → имя → «Widerruf bestätigen» → подтверждение получения письмом
            await page.ClickAsync(".account-withdraw a");
            await page.FillAsync("#name", "Erika Muster");
            await page.ClickAsync(".package-form button[type=submit]");
            await Assertions.Expect(page.Locator(".answer-message")).ToContainTextAsync(email);
            Assert.True(site.Mail.WithdrawalReceipts.TryGetValue(email, out var receipt) && receipt.Contains("Erika Muster"));
            await page.GotoAsync(Url("/ru/konto"));
            await Assertions.Expect(page.Locator(".account-balance strong")).ToHaveTextAsync(offer.FreeCreditsOnSignup.ToString());
            await Assertions.Expect(page.Locator(".account-withdraw")).ToHaveCountAsync(0);

            // Удаление аккаунта
            await page.CheckAsync("input[name=bestaetigt]");
            await page.ClickAsync("#loeschen button");
            await page.WaitForURLAsync(new Regex("/ru/konto/anmelden\\?geloescht=1"));
            await page.GotoAsync(Url("/ru/konto"));
            await page.WaitForURLAsync(new Regex("/ru/konto/anmelden"));
        }
        finally
        {
            if (accountId is { } id) await site.DeleteTestAccountAsync(id);
            await site.DeleteTestLoginLinksAsync(email);
        }
    }

    [E2EFact]
    public async Task Question_page_asks_to_sign_in_before_an_answer()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru/frage"));
        await Assertions.Expect(page.Locator(".get-answer__price")).ToContainTextAsync("Чтобы получить ответ, войдите");
        await page.FillAsync("#question", "Может ли арендодатель расторгнуть договор из-за собственных нужд?");
        await page.ClickAsync(".question-form button[type=submit]");
        // Без входа модель не вызывается и ничего не списывается
        await Assertions.Expect(page.Locator(".answer-message")).ToContainTextAsync("Чтобы получить ответ, войдите");
        await Assertions.Expect(page.Locator(".answer-message a[href^='/ru/konto/anmelden']")).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task Forged_form_without_antiforgery_token_is_rejected()
    {
        var context = await site.Browser.NewContextAsync();
        var response = await context.APIRequest.PostAsync(Url("/ru/konto-aktion/link-senden"),
            new() { Form = context.APIRequest.CreateFormData().Set("email", "x@example.de") });
        Assert.Equal(400, response.Status);
    }
}
