using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// Сквозная проверка глазами нового человека на телефоне 360 px (задание владельца 08.11.2026, п. 9): главная → поиск →
/// «Искать точнее» → норма → тема → тест на гражданство → вопрос → пакеты → назад, ru и de. На каждой странице: шапка
/// одна и та же (название — ссылка на главную, «Меню»), понятно, где человек (заголовок h1), и как вернуться (ссылка
/// «‹ …» на уровень выше; на главной не нужна); нет прокрутки вбок. GESETZPORTAL_WALK_SHOTS=&lt;папка&gt; — снимки шагов.
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class WalkthroughE2ETests(SiteFixture site)
{
    private sealed record Step(string Name, string Url, string H1, string? Up, bool Brand, bool Menu, int Overflow);

    private static async Task<Step> LookAsync(IPage page, string name)
    {
        var info = await page.EvaluateAsync<string[]>("""
            () => {
              const vis = e => e && e.getBoundingClientRect().width > 0 && getComputedStyle(e).visibility !== 'hidden';
              const h1 = document.querySelector('main h1');
              const up = [...document.querySelectorAll('main .trail__up, main .back-link a')].find(vis);
              return [location.pathname, h1 ? h1.textContent.trim() : '', up ? up.textContent.trim() : '',
                      // название сайта — или «где я» на его месте (норма, открытая на абзаце; D12): на главную — через «Меню»
                      vis(document.querySelector('.site-header a.brand')) || vis(document.querySelector('.header-where')) ? '1' : '0',
                      vis(document.querySelector('.header-toggle--menu > summary')) ? '1' : '0',
                      String(document.documentElement.scrollWidth - document.documentElement.clientWidth)];
            }
            """);
        return new Step(name, info[0], info[1], info[2].Length > 0 ? info[2] : null, info[3] == "1", info[4] == "1", int.Parse(info[5]));
    }

    private static async Task ShotAsync(IPage page, string lang, int n, string name)
    {
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_WALK_SHOTS") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir);
        await page.ScreenshotAsync(new() { Path = Path.Combine(dir, $"{lang}-{n:00}-{name}.png") });
    }

    [E2EFact]
    public async Task New_visitor_on_a_phone_never_gets_lost()
    {
        var problems = new List<string>();
        foreach (var (lang, question) in new[] { ("ru", "хозяин квартиры хочет меня выселить чтобы вселить своего друга"),
                                                  ("de", "Mein Vermieter will mir kündigen, weil sein Sohn einziehen möchte") })
        {
            await using var context = await site.Browser.NewContextAsync(new()
            {
                ViewportSize = new() { Width = 360, Height = 780 }, DeviceScaleFactor = 2, IsMobile = true, HasTouch = true,
                Locale = lang == "ru" ? "ru-RU" : "de-DE",
            });
            var page = await context.NewPageAsync();
            var steps = new List<Step>();
            var n = 0;
            async Task Record(string name)
            {
                await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
                steps.Add(await LookAsync(page, name));
                await ShotAsync(page, lang, ++n, name);
            }

            await page.GotoAsync($"{site.BaseUrl}/{lang}");
            await Record("главная");

            await page.FillAsync("#home-q", question);
            await page.Locator(".hero__form button[type=submit]").ClickAsync();
            await page.WaitForURLAsync(new Regex($"/{lang}/suche/"));
            await Record("поиск");

            var precise = page.Locator("section.search-precise button");
            if (await precise.CountAsync() > 0)
            {
                await precise.ClickAsync();
                await page.WaitForURLAsync(new Regex($"/{lang}/suche/"), new() { Timeout = 120_000 });
                await Record("искать-точнее");
            }

            await page.Locator("a.search-results__link").First.ClickAsync();
            await page.WaitForURLAsync(new Regex($"/{lang}/gesetze/"));
            await Record("норма");

            await page.GotoAsync($"{site.BaseUrl}/{lang}");
            await page.Locator("a[href*='/themen/']").First.ClickAsync();
            await page.WaitForURLAsync(new Regex($"/{lang}/themen/"));
            await Record("тема");

            await page.Locator(".header-toggle--menu > summary").ClickAsync();
            await page.Locator(".menu-panel a[href*='/lernen/']").ClickAsync();
            await page.WaitForURLAsync(new Regex($"/{lang}/lernen/"));
            await Record("тест");

            await page.GotoAsync($"{site.BaseUrl}/{lang}/frage");
            await Record("вопрос");

            await page.GotoAsync($"{site.BaseUrl}/{lang}/pakete");
            await Record("пакеты");

            await page.GoBackAsync();
            await Record("назад");

            foreach (var s in steps)
            {
                var where = $"{lang} «{s.Name}» ({s.Url})";
                if (!s.Brand) problems.Add($"{where}: нет названия сайта в шапке");
                if (!s.Menu) problems.Add($"{where}: нет «Меню» в шапке");
                if (s.H1.Length == 0) problems.Add($"{where}: нет заголовка h1 — непонятно, где человек");
                if (s.Url != $"/{lang}" && s.Up is null) problems.Add($"{where}: нет ссылки «‹ …» на уровень выше");
                if (s.Overflow > 1) problems.Add($"{where}: прокрутка вбок {s.Overflow}px");
            }
            if (Environment.GetEnvironmentVariable("GESETZPORTAL_WALK_SHOTS") is { Length: > 0 } dir)
                await File.WriteAllLinesAsync(Path.Combine(dir, $"{lang}-шаги.txt"),
                    steps.Select(s => $"{s.Name}\t{s.Url}\th1: {s.H1}\tвверх: {s.Up ?? "—"}"));
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
