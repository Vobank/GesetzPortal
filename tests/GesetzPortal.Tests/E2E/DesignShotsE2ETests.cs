using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// Снимки страниц «до/после» для владельца (задание 08.11.2026): не проверка, а инструмент. Запуск:
/// <code>
/// $env:GESETZPORTAL_E2E="1"; $env:GESETZPORTAL_DESIGN_SHOTS="docs\design\2026-11-08\before"
/// $env:GESETZPORTAL_DESIGN_PAGES="/ru,/ru/gesetze"; $env:GESETZPORTAL_DESIGN_WIDTHS="360,1920"   # по умолчанию 360, 768, 1280, 1920
/// $env:GESETZPORTAL_DESIGN_FULL="1"   # вся страница, а не первый экран
/// $env:GESETZPORTAL_DESIGN_ELEMENT=".site-footer"   # только этот элемент
/// $env:GESETZPORTAL_DESIGN_THEMES="light,dark"   # темы (по умолчанию светлая); имя файла — «ширина-тема-адрес.png»
/// dotnet test GesetzPortal.slnx --filter FullyQualifiedName~DesignShots
/// </code>
/// Имя файла: «ширина-адрес.png». Без GESETZPORTAL_DESIGN_SHOTS ничего не делает.
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class DesignShotsE2ETests(SiteFixture site)
{
    [E2EFact]
    public async Task Save_design_shots()
    {
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_DESIGN_SHOTS") is not { Length: > 0 } dir) return;
        Directory.CreateDirectory(dir);
        var pages = (Environment.GetEnvironmentVariable("GESETZPORTAL_DESIGN_PAGES") ?? "/ru,/de")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var widths = (Environment.GetEnvironmentVariable("GESETZPORTAL_DESIGN_WIDTHS") ?? "360,768,1280,1920")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(int.Parse);
        var full = Environment.GetEnvironmentVariable("GESETZPORTAL_DESIGN_FULL") == "1";
        // GESETZPORTAL_DESIGN_ELEMENT=".site-footer" — снимок только этого элемента
        var element = Environment.GetEnvironmentVariable("GESETZPORTAL_DESIGN_ELEMENT");

        var themes = (Environment.GetEnvironmentVariable("GESETZPORTAL_DESIGN_THEMES") ?? "light")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var theme in themes)
        foreach (var width in widths)
        {
            var phone = width < 600;
            await using var context = await site.Browser.NewContextAsync(new()
            {
                ViewportSize = new() { Width = width, Height = phone ? 780 : width < 1000 ? 1024 : 1000 },
                DeviceScaleFactor = phone ? 2 : 1, IsMobile = phone, HasTouch = phone, Locale = "ru-RU",
                ColorScheme = theme == "dark" ? ColorScheme.Dark : ColorScheme.Light,
            });
            var page = await context.NewPageAsync();
            foreach (var path in pages)
            {
                // «путь#селектор» — снимок после нажатия на элемент (например, фокус в поле поиска)
                var parts = path.Split('#', 2);
                // Полный адрес (file:///…/макет.html) — макеты вне сайта; иначе — путь на сайте
                await page.GotoAsync(parts[0].Contains("://", StringComparison.Ordinal) ? parts[0] : site.BaseUrl + parts[0]);
                if (parts.Length == 2) { await page.Locator(parts[1]).First.ClickAsync(); await page.WaitForTimeoutAsync(400); } // анимация
                var name = themes.Length > 1 ? $"{width}-{theme}-{Slug(path)}.png" : $"{width}-{Slug(path)}.png";
                if (element is { Length: > 0 })
                    await page.Locator(element).First.ScreenshotAsync(new() { Path = Path.Combine(dir, name) });
                else
                    await page.ScreenshotAsync(new() { Path = Path.Combine(dir, name), FullPage = full });
            }
        }
    }

    private static string Slug(string path)
    {
        if (path.Contains("://", StringComparison.Ordinal)) path = Path.GetFileNameWithoutExtension(path);
        var s = new string(path.Trim('/').Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        while (s.Contains("--", StringComparison.Ordinal)) s = s.Replace("--", "-", StringComparison.Ordinal);
        // Имя не длиннее 50 знаков: адрес поиска с вопросом в %-кодах давал имя длиннее 260 знаков пути Windows
        if (s.Length > 50) s = s[..50].TrimEnd('-');
        return s.Length == 0 ? "start" : s;
    }
}
