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
