using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// Дизайн A (задание 09.11.2026): на ширинах 360, 390, 768, 1280 и 1920 px нет прокрутки вбок, ничего не прижато к одному
/// краю, главная — по центру; на телефоне 8 главных законов и кнопка «Все законы», на компьютере 12; полоса доверия — с
/// датой и числом законов из базы; полоски «This page is also available in …» нет.
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class DesignAE2ETests(SiteFixture site)
{
    [E2EFact]
    public async Task Home_is_centred_without_horizontal_scroll_on_all_widths()
    {
        var problems = new List<string>();
        foreach (var lang in new[] { "ru", "de" })
        foreach (var width in new[] { 360, 390, 768, 1280, 1920 })
        foreach (var scheme in new[] { ColorScheme.Light, ColorScheme.Dark })
        {
            var phone = width < 600;
            await using var context = await site.Browser.NewContextAsync(new()
            {
                ViewportSize = new() { Width = width, Height = 900 }, IsMobile = phone, HasTouch = phone, ColorScheme = scheme,
            });
            var page = await context.NewPageAsync();
            await page.GotoAsync($"{site.BaseUrl}/{lang}");
            var m = await page.EvaluateAsync<double[]>("""
                () => {
                  const r = s => document.querySelector(s).getBoundingClientRect();
                  const vw = document.documentElement.clientWidth;
                  const centre = b => (b.left + b.right) / 2 - vw / 2;
                  const visible = s => [...document.querySelectorAll(s)].filter(e => e.getBoundingClientRect().width > 0).length;
                  return [document.documentElement.scrollWidth - vw,          // 0 прокрутка вбок
                          centre(r('.hero__inner')),                          // 1 главный блок по центру
                          centre(r('.topics .home__frame')),                  // 2 темы по центру
                          centre(r('.home-laws .home__frame')),               // 3 законы по центру
                          visible('.home-laws__grid li'),                     // 4 сколько плиток законов видно
                          visible('.home-laws__all-button'),                  // 5 кнопка «Все законы» (телефон)
                          visible('.lang-hint'),                              // 6 полоски языка нет
                          visible('.trust-strip__count')];                    // 7 число законов (компьютер)
                }
                """);
            var where = $"{lang} {width} {scheme}";
            if (m[0] > 0) problems.Add($"{where}: прокрутка вбок {m[0]} px");
            for (var i = 1; i <= 3; i++) if (Math.Abs(m[i]) > 2) problems.Add($"{where}: блок {i} не по центру (сдвиг {m[i]:F0} px)");
            if (m[4] != (phone ? 8 : 12)) problems.Add($"{where}: плиток законов {m[4]}, нужно {(phone ? 8 : 12)}");
            if (m[5] != (phone ? 1 : 0)) problems.Add($"{where}: кнопка «Все законы» {(phone ? "не видна" : "видна")}");
            if (m[6] != 0) problems.Add($"{where}: полоска «also available»");
            if (m[7] != (width >= 768 ? 1 : 0)) problems.Add($"{where}: число законов в полосе доверия {(m[7] == 0 ? "не видно" : "видно")}");
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    // Дата и число законов — из базы, не вписаны руками; число — со словом в нужной форме
    [E2EFact]
    public async Task Trust_strip_shows_date_and_law_count_from_the_database()
    {
        await using var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1440, Height = 900 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync($"{site.BaseUrl}/ru");
        var strip = await page.Locator(".trust-strip").InnerTextAsync();
        Assert.Matches(@"Состояние текстов: \d{2}\.\d{2}\.\d{4}", strip);
        Assert.Matches(@"\d[\d  ]* (закон и постановление|закона и постановления|законов и постановлений)", strip);
        var footer = await page.Locator(".site-footer").InnerTextAsync();
        Assert.Matches(@"Источник: gesetze-im-internet\.de · состояние \d{2}\.\d{2}\.\d{4}", footer);
    }
}
