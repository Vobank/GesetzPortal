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

    private static async Task ShotAsync(IPage page, string name)
    {
        // GESETZPORTAL_SHOTS=<папка> — снимки для владельца
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_SHOTS") is { Length: > 0 } dir)
        {
            Directory.CreateDirectory(dir);
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, name + ".png"), FullPage = true });
        }
    }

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
            await Assertions.Expect(page.Locator(".status-note")).ToContainTextAsync("Черновик, не проверено");
            await Assertions.Expect(page.Locator(".package")).ToHaveCountAsync(offer.Packages.Count);
            await AssertNoHorizontalScrollAsync(page);
            // «Войти» в шапке (значок на телефоне) — ко входу
            await Assertions.Expect(page.Locator(".header-account")).ToHaveAttributeAsync("href", "/ru/konto/anmelden");
            await Assertions.Expect(page.Locator(".header-account")).ToHaveAttributeAsync("aria-label", "Войти");

            // Выбор пакета без входа → вход → «Зарегистрироваться» → письмо → «Подтвердить адрес» → обратно к заказу (D73)
            await page.ClickAsync($"a[href='/ru/pakete/bestellen/{package.Code}']");
            await page.WaitForURLAsync(new Regex("/ru/konto/anmelden"));
            await page.ClickAsync("a[href^='/ru/konto/registrieren']");
            await page.FillAsync("#email", email);
            await page.FillAsync("#password", SiteFixture.TestPassword);
            await page.ClickAsync(".account-form button[type=submit]");
            await page.WaitForURLAsync(new Regex("gesendet=1"));
            await site.ConfirmAsync(page, email);
            await page.WaitForURLAsync(new Regex($"/ru/pakete/bestellen/{package.Code}$"));
            accountId = await site.AccountIdAsync(email);
            // После входа в шапке — «Мой аккаунт»
            await Assertions.Expect(page.Locator(".header-account")).ToHaveAttributeAsync("href", "/ru/konto");
            await Assertions.Expect(page.Locator(".header-account")).ToHaveAttributeAsync("aria-label", "Мой аккаунт");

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

            // «Мои данные» (D73): перед удалением видно, что оплаченные ответы пропадут; файл с данными — с заказом и квитанцией
            await page.GotoAsync(Url("/ru/konto/daten"));
            await Assertions.Expect(page.Locator(".delete-warning")).ToContainTextAsync($"Из них оплачено и не использовано: {package.Credits}");
            await ShotAsync(page, "ru-360-moi-dannye");
            var download = await page.RunAndWaitForDownloadAsync(() => page.ClickAsync("form[action$='/konto-aktion/daten-export'] button"));
            Assert.Matches("^gesetzportal-daten-\\d{4}-\\d{2}-\\d{2}\\.json$", download.SuggestedFilename);
            var exported = await File.ReadAllTextAsync((await download.PathAsync())!);
            Assert.Contains(email, exported);
            Assert.Contains("\"receiptNumber\"", exported);
            Assert.DoesNotContain("PasswordHash", exported);
            await page.GotoAsync(Url("/ru/konto"));

            // «Vertrag widerrufen» → имя → «Widerruf bestätigen» → подтверждение получения письмом
            await page.ClickAsync(".account-withdraw a");
            await page.FillAsync("#name", "Erika Muster");
            await page.ClickAsync(".package-form button[type=submit]");
            await Assertions.Expect(page.Locator(".answer-message")).ToContainTextAsync(email);
            Assert.Contains("Erika Muster", (await site.Mail.WaitForAsync(email, GesetzPortal.Web.Mail.AccountMails.Withdrawal)).Text);
            await page.GotoAsync(Url("/ru/konto"));
            await Assertions.Expect(page.Locator(".account-balance strong")).ToHaveTextAsync(offer.FreeCreditsOnSignup.ToString());
            await Assertions.Expect(page.Locator(".account-withdraw")).ToHaveCountAsync(0);

            // Удаление аккаунта — на «Мои данные»: пароль и «Удалить? Это нельзя отменить.»; письмо «Аккаунт удалён»
            await page.GotoAsync(Url("/ru/konto/daten"));
            await page.FillAsync("#delete-password", SiteFixture.TestPassword);
            await page.CheckAsync("input[name='Input.Confirmed']");
            await page.ClickAsync("#loeschen button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/konto/anmelden\\?geloescht=1"));
            await site.Mail.WaitForAsync(email, GesetzPortal.Web.Mail.AccountMails.AccountDeleted);
            await page.GotoAsync(Url("/ru/konto"));
            await page.WaitForURLAsync(new Regex("/ru/konto/anmelden"));
        }
        finally
        {
            if (accountId is { } id) await site.DeleteTestAccountAsync(id);
            await site.DeleteTestAccountAsync(email);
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

    // Раскладка страницы пакетов (задание владельца 08.11.2026, п. 5)
    [E2EFact]
    public async Task Packages_page_shows_free_offer_steps_example_and_even_cards()
    {
        foreach (var (width, phone) in new[] { (390, true), (1280, false) })
        {
            await using var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 900 }, IsMobile = phone });
            var page = await context.NewPageAsync();
            foreach (var lang in new[] { "ru", "de" })
            {
                await page.GotoAsync(Url($"/{lang}/pakete"));
                var where = $"{lang} @ {width}px";
                // Бесплатные ответы — наверху, с кнопкой; без входа кнопка ведёт ко входу и потом к вопросу
                var free = page.Locator(".package-free");
                await Assertions.Expect(free.Locator("a.button")).ToHaveAttributeAsync("href", $"/{lang}/konto/anmelden?zurueck=%2F{lang}%2Ffrage");
                var freeTop = (await free.BoundingBoxAsync())!.Y;
                var cardsTop = (await page.Locator(".package-list").BoundingBoxAsync())!.Y;
                Assert.True(freeTop < cardsTop, $"{where}: бесплатные ответы не над карточками");
                Assert.Equal(3, await page.Locator(".steps li").CountAsync());
                // Отрывок настоящего ответа со ссылкой «посмотреть целиком»
                await Assertions.Expect(page.Locator(".package-example a[href$='/pakete/beispiel']")).ToBeVisibleAsync();
                // Карточки: цена крупно, кнопка во всю ширину, одной высоты; на телефоне — друг под другом
                var m = await page.EvaluateAsync<double[]>("""
                    () => {
                      const cards = [...document.querySelectorAll('.package')].map(c => c.getBoundingClientRect());
                      const price = parseFloat(getComputedStyle(document.querySelector('.package__price')).fontSize);
                      const vat = parseFloat(getComputedStyle(document.querySelector('.package__vat')).fontSize);
                      const each = parseFloat(getComputedStyle(document.querySelector('.package__each')).fontSize);
                      const card = document.querySelector('.package'), btn = card.querySelector('.package__choose');
                      const cs = getComputedStyle(card);
                      const inner = card.clientWidth - parseFloat(cs.paddingLeft) - parseFloat(cs.paddingRight);
                      return [Math.max(...cards.map(c => c.height)) - Math.min(...cards.map(c => c.height)),
                              new Set(cards.map(c => Math.round(c.left))).size, price, vat, each,
                              Math.abs(btn.getBoundingClientRect().width - inner)];
                    }
                    """);
                Assert.True(m[0] < 1, $"{where}: карточки разной высоты");
                Assert.Equal(phone ? 1 : 3, (int)m[1]);
                Assert.True(m[2] > m[3] && m[3] > m[4], $"{where}: цена {m[2]}, НДС {m[3]}, за ответ {m[4]} — не по убыванию");
                Assert.True(m[5] < 1, $"{where}: кнопка не во всю ширину карточки");
                // Право отзыва — одной строкой с «подробнее»; без «популярный» / «лучший выбор»
                await Assertions.Expect(page.Locator("details.package-withdrawal summary")).ToBeVisibleAsync();
                var text = (await page.Locator("main").InnerTextAsync()).ToLowerInvariant();
                Assert.DoesNotContain("популяр", text);
                Assert.DoesNotContain("лучший", text);
                Assert.DoesNotContain("beliebt", text);
                Assert.DoesNotContain("empfohlen", text);
            }
        }
        // Пример целиком открывается; ссылки на нормы — на страницы норм
        var p2 = await site.PhoneAsync();
        await p2.GotoAsync(Url("/ru/pakete/beispiel"));
        await Assertions.Expect(p2.Locator(".answer__reasoning a[href^='/ru/gesetze/bgb/536']").First).ToBeVisibleAsync();
    }
}
