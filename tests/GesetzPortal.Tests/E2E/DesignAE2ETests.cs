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

    /// <summary>
    /// Шапка на компьютере (исправление 10.11.2026): части шапки не наезжают друг на друга — на 1280 px по-русски
    /// «GesetzPortal» наезжал на «Темы»; проверка ширин искала только прокрутку вбок и наложение не ловила.
    /// </summary>
    [E2EFact]
    public async Task Header_parts_do_not_overlap_on_desktop_widths()
    {
        var problems = new List<string>();
        foreach (var lang in new[] { "ru", "de", "uk" })
        foreach (var path in new[] { "", "/gesetze", "/gesetze/bgb/573", "/konto/anmelden" })
        foreach (var width in new[] { 1024, 1152, 1280, 1366, 1440, 1600, 1920 })
        {
            await using var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 800 } });
            var page = await context.NewPageAsync();
            await page.GotoAsync($"{site.BaseUrl}/{lang}{path}");
            var overlaps = await page.EvaluateAsync<string[]>("""
                () => {
                  const parts = ['.brand', '.header-where', '.site-nav a', '.header-search input', '.header-search button',
                                 '.header-account', '.lang-switch, .header-lang']
                    .flatMap(s => [...document.querySelectorAll('.site-header ' + s)])
                    .filter(e => { const b = e.getBoundingClientRect(); return b.width > 0 && b.height > 0; });
                  const out = [];
                  for (let i = 0; i < parts.length; i++)
                    for (let j = i + 1; j < parts.length; j++) {
                      if (parts[i].contains(parts[j]) || parts[j].contains(parts[i])) continue;
                      const a = parts[i].getBoundingClientRect(), b = parts[j].getBoundingClientRect();
                      const x = Math.min(a.right, b.right) - Math.max(a.left, b.left);
                      const y = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top);
                      if (x > 1 && y > 1) out.push((parts[i].className || parts[i].tagName) + ' / ' + (parts[j].textContent || parts[j].className).trim().slice(0, 20));
                    }
                  if (document.documentElement.scrollWidth > document.documentElement.clientWidth) out.push('прокрутка вбок');
                  return out;
                }
                """);
            foreach (var o in overlaps) problems.Add($"{lang}{path} {width}: {o}");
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
