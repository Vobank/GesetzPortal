using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>Вопрос о праве земель на странице поиска (Q27): честная надпись и порталы 16 земель.</summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class LandLawE2ETests(SiteFixture site)
{
    private static async Task ShotAsync(IPage page, string name)
    {
        // GESETZPORTAL_SHOTS=<папка> — снимки для владельца
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_SHOTS") is { } dir)
        {
            Directory.CreateDirectory(dir);
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, name + ".png"), FullPage = true });
        }
    }

    [E2EFact]
    public async Task School_question_says_there_is_no_federal_law_and_shows_no_random_norms()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(site.BaseUrl + "/ru/suche?q=" + Uri.EscapeDataString("Сын не ходит в школу, обязан ли он туда ходить и что нам за это будет?"));
        var block = page.Locator("section.land-law");
        await Assertions.Expect(block).ToBeVisibleAsync();
        await Assertions.Expect(block).ToContainTextAsync("законы федеральных земель");
        await Assertions.Expect(block).ToContainTextAsync("Подходящих федеральных норм нет");
        Assert.Equal(0, await page.Locator("a.search-results__link").CountAsync());
        await block.Locator("summary").ClickAsync();
        Assert.Equal(16, await block.Locator(".land-law__portals li a").CountAsync());
        await ShotAsync(page, "ru-schule");
    }

    [E2EFact]
    public async Task Police_question_shows_land_law_notice_and_federal_norms()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(site.BaseUrl + "/ru/suche?q=" + Uri.EscapeDataString("Полиция остановила меня на улице и требует показать паспорт и сумку. Что ей можно?"));
        var block = page.Locator("section.land-law");
        await Assertions.Expect(block).ToBeVisibleAsync();
        await Assertions.Expect(block.Locator("a[href*='/gesetze/stvo/36']")).ToBeVisibleAsync();
        Assert.True(await page.Locator("a.search-results__link").CountAsync() > 0);
        await ShotAsync(page, "ru-polizei");
    }
}

/// <summary>«Искать точнее» (P9): кнопка с подписью об ИИ; после нажатия — поиск с переписанным вопросом (локально gemma).</summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class PreciseSearchE2ETests(SiteFixture site)
{
    [E2EFact]
    public async Task Precise_search_button_rewrites_the_question_only_after_click()
    {
        var page = await site.PhoneAsync();
        // Поиск ограничен 30 запросами в минуту (D30): после других проверок — подождать минуту при 429
        var url = site.BaseUrl + "/ru/suche?q=" + Uri.EscapeDataString("хозяин квартиры хочет меня выселить чтобы вселить своего друга");
        if ((await page.GotoAsync(url))?.Status == 429)
        {
            await Task.Delay(TimeSpan.FromSeconds(61));
            await page.GotoAsync(url);
        }
        var box = page.Locator("section.search-precise");
        await Assertions.Expect(box).ToBeVisibleAsync();
        await Assertions.Expect(box).ToContainTextAsync("ИИ");
        Assert.Equal(0, await page.Locator(".search-rewritten").CountAsync()); // без нажатия модель не вызывается
        Assert.Equal(0, await page.Locator(".search-ai-note").CountAsync());
        await box.Locator("button").ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/ru/suche/"));
        await Assertions.Expect(page.Locator("section.search-precise")).ToHaveCountAsync(0);
        Assert.True(await page.Locator("a.search-results__link").CountAsync() > 0);
        // Нейтральная подпись (S21): без «для вашего случая»
        await Assertions.Expect(page.Locator(".search-ai-note")).ToHaveTextAsync("Возможно, подходящие нормы. Подобрано с помощью ИИ — проверяйте текст нормы.");
    }
}
