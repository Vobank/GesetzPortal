using System.Text.RegularExpressions;
using GesetzPortal.Web.Learning;
using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// «Мой путь подготовки» (решение владельца 08.11.2026, Q28 — вариант А для обучения): неверный ответ попадает в «Мои
/// ошибки» и в историю (только в браузере); «Спросить про этот вопрос» открывает страницу вопроса с готовым текстом.
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class LearnPathE2ETests(SiteFixture site)
{
    [E2EFact]
    public async Task Wrong_answer_appears_in_mistakes_and_history_and_can_be_asked_about()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(site.BaseUrl + LearnLinks.MyPath("ru"));
        await Assertions.Expect(page.Locator("[data-learn-mistakes-empty]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-learn-history-empty]")).ToBeVisibleAsync();

        // Вопрос 4 (верно — «Meinungsfreiheit», вариант 3): выбран первый вариант — ошибка
        await page.GotoAsync(site.BaseUrl + LearnLinks.Question("ru", "I-004", "grundrechte", 0));
        await Assertions.Expect(page.Locator("[data-learn-record='I-004'][data-learn-correct='0']")).ToHaveCountAsync(1);

        await page.GotoAsync(site.BaseUrl + LearnLinks.MyPath("ru"));
        var mistake = page.Locator("[data-mistake-id='I-004']");
        await Assertions.Expect(mistake).ToBeVisibleAsync();
        await Assertions.Expect(mistake).ToContainTextAsync("Meinungsfreiheit");
        await Assertions.Expect(page.Locator("[data-mistake-id='I-024']")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("[data-learn-history] li")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator("[data-learn-history]")).ToContainTextAsync("Вопросов пройдено: 1");
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_SHOTS") is { Length: > 0 } dir)
        {
            Directory.CreateDirectory(dir);
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, "ru-360-moi-put.png"), FullPage = true });
        }

        // «Спросить про этот вопрос» — страница вопроса с готовым текстом
        await mistake.Locator("a[href*='/frage?test=']").ClickAsync();
        await page.WaitForURLAsync(new Regex(@"/ru/frage\?test=I-004$"));
        await Assertions.Expect(page.Locator("#question")).ToHaveValueAsync(new Regex("^Вопрос 4 теста «Leben in Deutschland».*Meinungsfreiheit"));

        // Правильный ответ убирает ошибку
        await page.GotoAsync(site.BaseUrl + LearnLinks.Question("ru", "I-004", "grundrechte", 2));
        await page.GotoAsync(site.BaseUrl + LearnLinks.MyPath("ru"));
        await Assertions.Expect(page.Locator("[data-mistake-id='I-004']")).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator("[data-learn-mistakes-empty]")).ToBeVisibleAsync();
    }
}
