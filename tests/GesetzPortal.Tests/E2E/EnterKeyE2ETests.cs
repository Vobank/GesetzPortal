using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// Enter в полях (замечание владельца 09.11.2026, п. 1): в полях поиска Enter отправляет, Shift+Enter — новая строка;
/// платное «Получить ответ» — только кнопкой. Подсказка «Enter — отправить…» — только на компьютере.
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class EnterKeyE2ETests(SiteFixture site)
{
    private string Url(string path) => site.BaseUrl + path;

    [E2EFact]
    public async Task Enter_submits_search_and_shift_enter_adds_a_line()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru"));
        var field = page.Locator("#home-q");
        await field.FillAsync("Kuendigung");
        await field.PressAsync("Shift+Enter");
        await field.PressSequentiallyAsync("Eigenbedarf");
        Assert.Equal("Kuendigung\nEigenbedarf", await field.InputValueAsync());
        Assert.EndsWith("/ru", page.Url.TrimEnd('/'));

        await field.PressAsync("Enter");
        await page.WaitForURLAsync(new Regex("/ru/such"));
        // На странице поиска — то же поле, и Enter снова отправляет
        var again = page.Locator("#search-q");
        await again.FillAsync("Mieterhöhung");
        var before = page.Url;
        await again.PressAsync("Enter");
        await page.WaitForURLAsync(u => u != before);
    }

    [E2EFact]
    public async Task Hint_is_shown_on_desktop_only()
    {
        var phone = await site.PhoneAsync();
        await phone.GotoAsync(Url("/ru"));
        await Assertions.Expect(phone.Locator(".enter-hint")).ToBeHiddenAsync();

        var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 }, Locale = "ru-RU" });
        var desktop = await context.NewPageAsync();
        await desktop.GotoAsync(Url("/ru"));
        await Assertions.Expect(desktop.Locator(".enter-hint")).ToBeVisibleAsync();
        await Assertions.Expect(desktop.Locator(".enter-hint")).ToContainTextAsync("Shift+Enter");
    }
}
