using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// Шапка на компьютере (задание 08.11.2026): во всю ширину, название у левого края, язык у правого, разделы и поиск — по
/// центру; поле и кнопка поиска — один элемент одной высоты; подсказка в поле не обрезается — на всех 12 языках.
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class HeaderE2ETests(SiteFixture site)
{
    private static readonly string[] Languages = ["de", "ru", "en", "uk", "tr", "pl", "ro", "hr", "it", "es", "fr", "pt"];

    [E2EFact]
    public async Task Desktop_header_spans_the_width_and_centers_menu_and_search()
    {
        foreach (var width in new[] { 1280, 1920 })
        {
            await using var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 900 } });
            var page = await context.NewPageAsync();
            foreach (var lang in Languages)
            {
                await page.GotoAsync($"{site.BaseUrl}/{lang}/gesetze/bgb");
                var m = await page.EvaluateAsync<double[]>("""
                    () => {
                      const r = s => document.querySelector(s).getBoundingClientRect();
                      const vw = document.documentElement.clientWidth;
                      const brand = r('.brand'), lang = r('.lang-switch summary'), center = r('.header-center');
                      const input = document.querySelector('#header-q'), button = r('.header-search button'), box = r('.header-search form');
                      const ctx = document.createElement('canvas').getContext('2d');
                      const cs = getComputedStyle(input);
                      ctx.font = `${cs.fontWeight} ${cs.fontSize} ${cs.fontFamily}`;
                      const text = ctx.measureText(input.placeholder).width;
                      const room = input.clientWidth - parseFloat(cs.paddingLeft) - parseFloat(cs.paddingRight);
                      const top = r('.site-header').top;
                      return [vw, brand.left, vw - lang.right, (center.left + center.right) / 2 - vw / 2,
                              input.getBoundingClientRect().height, button.height, box.height, room - text,
                              Math.abs(brand.top + brand.height / 2 - (center.top + center.height / 2)),
                              document.documentElement.scrollWidth - vw];
                    }
                    """);
                var where = $"{lang} @ {width}px";
                Assert.True(m[1] <= 40, $"{where}: название не у левого края ({m[1]}px)");
                Assert.True(m[2] <= 40, $"{where}: язык не у правого края ({m[2]}px)");
                Assert.True(Math.Abs(m[3]) <= 2, $"{where}: разделы и поиск не по центру (сдвиг {m[3]}px)");
                Assert.True(Math.Abs(m[4] - m[5]) < 0.5 && m[6] - m[5] <= 2, $"{where}: поле {m[4]}, кнопка {m[5]}, рамка {m[6]} — разной высоты");
                Assert.True(m[7] >= 0, $"{where}: подсказка в поле обрезается (не хватает {-m[7]:F0}px)");
                Assert.True(m[8] <= 2, $"{where}: шапка не в один ряд");
                Assert.True(m[9] <= 0, $"{where}: горизонтальная прокрутка");
            }
        }
    }

    [E2EFact]
    public async Task Language_hint_disappears_once_the_visitor_reads_on_in_the_page_language()
    {
        // Браузер по-немецки, человек открыл русскую страницу по прямой ссылке — подсказка «есть и на немецком» уместна;
        // прочитал дальше по-русски (ссылка внутри сайта) — язык выбран, подсказки больше нет и при новом прямом заходе
        await using var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 }, Locale = "de-DE" });
        var page = await context.NewPageAsync();
        await page.GotoAsync($"{site.BaseUrl}/ru/gesetze");
        await Assertions.Expect(page.Locator(".lang-hint")).ToBeVisibleAsync();
        await page.Locator(".site-nav a[href='/ru/glossar']").ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/ru/glossar$"));
        await page.GotoAsync($"{site.BaseUrl}/ru/gesetze/bgb");
        Assert.Equal(0, await page.Locator(".lang-hint").CountAsync());
    }

    [E2EFact]
    public async Task Search_field_focus_is_one_visible_frame_around_field_and_button()
    {
        await using var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync($"{site.BaseUrl}/ru/gesetze/bgb");
        await page.Locator("#header-q").FocusAsync();
        var styles = await page.EvaluateAsync<string[]>("""
            () => [getComputedStyle(document.querySelector('.header-search form')).outlineStyle,
                   getComputedStyle(document.querySelector('.header-search form')).outlineWidth,
                   getComputedStyle(document.querySelector('#header-q')).outlineStyle]
            """);
        Assert.Equal("solid", styles[0]);   // рамка — у всего элемента
        Assert.Equal("3px", styles[1]);     // заметная
        Assert.Equal("none", styles[2]);    // у поля второй рамки нет
    }
}
