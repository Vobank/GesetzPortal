using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// «Все законы» (задание владельца 08.11.2026, п. 6): поиск и 12 главных законов сверху, остальные — «ещё»; отрасль, вид
/// акта и буква — в «Фильтры» (на телефоне — выезжающая панель); выбранные фильтры над списком снимаются одним нажатием;
/// список начинается на первом экране и на телефоне, и на компьютере.
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class LawListE2ETests(SiteFixture site)
{
    [E2EFact]
    public async Task List_starts_on_the_first_screen_on_phone_and_desktop()
    {
        foreach (var (width, height, phone) in new[] { (360, 740, true), (390, 844, true), (1280, 800, false), (1920, 1000, false) })
        {
            await using var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = phone, HasTouch = phone });
            var page = await context.NewPageAsync();
            foreach (var lang in new[] { "ru", "de" })
            {
                await page.GotoAsync($"{site.BaseUrl}/{lang}/gesetze");
                var firstLaw = await page.Locator(".law-list a").First.BoundingBoxAsync();
                Assert.True(firstLaw!.Y + 24 <= height, $"{lang} @ {width}×{height}: первый закон на {firstLaw.Y:F0}px — не на первом экране");
                Assert.Equal(12, await page.Locator(".main-laws > ul > li:not(.main-laws__more) a").CountAsync());
                Assert.False(await page.Locator("details.filters").EvaluateAsync<bool>("d => d.open"), "«Фильтры» должны быть свёрнуты");
                Assert.False(await page.Locator(".area-filter").IsVisibleAsync());
            }
        }
    }

    [E2EFact]
    public async Task Phone_filters_slide_in_and_chosen_filters_are_removable_with_one_tap()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync($"{site.BaseUrl}/ru/gesetze");
        await page.Locator(".filters__toggle").ClickAsync();
        var panel = page.Locator(".filters__panel");
        await Assertions.Expect(panel).ToBeVisibleAsync();
        Assert.Equal("fixed", await panel.EvaluateAsync<string>("e => getComputedStyle(e).position"));
        await Assertions.Expect(page.Locator(".filters__close-label")).ToBeVisibleAsync();

        // Вид акта «Постановления» → фильтр виден над списком и снимается одним нажатием
        await panel.Locator(".kind-filter a").Nth(2).ClickAsync();
        await page.WaitForURLAsync(new Regex("art="));
        var chip = page.Locator(".active-filters .chip-remove");
        await Assertions.Expect(chip).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator(".filters__count")).ToHaveTextAsync("1");
        await chip.ClickAsync();
        await page.WaitForURLAsync(new Regex("/ru/gesetze$"));
        await Assertions.Expect(page.Locator(".active-filters")).ToHaveCountAsync(0);
    }

    [E2EFact]
    public async Task More_main_laws_open_in_place()
    {
        await using var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync($"{site.BaseUrl}/de/gesetze");
        var more = page.Locator(".main-laws__more");
        Assert.False(await more.Locator("ul a").First.IsVisibleAsync());
        await more.Locator("summary").ClickAsync();
        Assert.True(await more.Locator("ul a").CountAsync() > 0);
        await Assertions.Expect(more.Locator("ul a").First).ToBeVisibleAsync();
    }
}
