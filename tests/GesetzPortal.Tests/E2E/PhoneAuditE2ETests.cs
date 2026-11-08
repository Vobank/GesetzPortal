using System.Text;
using System.Text.Json;
using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// Обход основных страниц на телефоне (задание владельца, ночь 06.11.2026, шаг 4): ru и de, ширина 360 и 390 px,
/// светлая и тёмная тема. Проверяется: нет прокрутки вбок; кнопки и ссылки-элементы управления не ниже 44 px (ссылки
/// внутри текста не считаются); на каждой странице видно название сайта — ссылка на главную, а на всех, кроме главной, —
/// ссылка «на уровень выше» (‹ …). Контраст и прочее по WCAG 2.1 AA — axe-core, если задан путь к axe.min.js:
/// <code>
/// $env:GESETZPORTAL_E2E = "1"; $env:GESETZPORTAL_AXE_JS = "C:\…\axe-core\axe.min.js"
/// $env:GESETZPORTAL_AUDIT_OUT = "C:\…\audit"   # по желанию: отчёт audit.md и снимки страниц с замечаниями
/// dotnet test GesetzPortal.slnx --filter "FullyQualifiedName~PhoneAuditE2ETests"
/// </code>
/// axe-core в репозиторий не кладём (чужая библиотека, 0,5 МБ) — без него контраст не проверяется, остальное проверяется.
/// </summary>
[Collection("E2E")]
[Trait("Category", "E2E")]
public class PhoneAuditE2ETests(SiteFixture site)
{
    /// <summary>Страницы обхода (обучение и письма включены в режиме Development, на запущенном сайте — нет).</summary>
    public static IReadOnlyList<(string Name, string Path)> Pages(string lang) =>
    [
        ("главная", $"/{lang}"),
        ("список законов", $"/{lang}/gesetze"),
        ("закон", $"/{lang}/gesetze/bgb"),
        ("норма", $"/{lang}/gesetze/bgb/573"),
        ("поиск", $"/{lang}/suche"),
        ("результаты поиска", $"/{lang}/suche?q=Kündigung Eigenbedarf"),
        ("ничего не найдено", $"/{lang}/suche?q=xqzvbnmklp"),
        ("404", $"/{lang}/gesetze/gibt-es-nicht"),
        ("сообщить об ошибке", $"/{lang}/fehler"),
        ("глоссарий", $"/{lang}/glossar"),
        ("обучение", $"/{lang}/lernen/einbuergerungstest"),
        ("тема теста", $"/{lang}/lernen/einbuergerungstest/thema/grundrechte"),
        ("вопрос теста", $"/{lang}/lernen/einbuergerungstest/frage/I-021?antwort=1"),
        ("пробный экзамен", $"/{lang}/lernen/einbuergerungstest/pruefung?land=BY"),
        ("мой путь подготовки", $"/{lang}/lernen/einbuergerungstest/mein-weg"),
        ("карточки", $"/{lang}/lernen/karten"),
        ("Impressum", $"/{lang}/impressum"),
        ("Datenschutz", $"/{lang}/datenschutz"),
        ("пакеты", $"/{lang}/pakete"),
        ("вход", $"/{lang}/konto/anmelden"),
    ];

    private const string CheckScript = """
        (openPanels) => {
          if (openPanels) document.querySelectorAll('details.header-toggle, details.lang-switch').forEach(d => d.open = true);
          const vw = document.documentElement.clientWidth;
          const overflow = document.documentElement.scrollWidth - window.innerWidth;
          const label = e => e.tagName.toLowerCase() + (e.classList.length ? '.' + [...e.classList].join('.') : '')
            + ' "' + (e.textContent || e.getAttribute('aria-label') || e.name || '').trim().replace(/\s+/g, ' ').slice(0, 30) + '"';
          const wide = [...document.querySelectorAll('body *')].filter(e => {
            const b = e.getBoundingClientRect(); if (b.width === 0) return false;
            if (e.closest('.chips, .main-laws ul, .alphabet, .gp-table, .visually-hidden, .skip-link')) return false; // листаются вбок намеренно
            return b.right > vw + 1;
          }).slice(0, 5).map(e => label(e) + ' right=' + Math.round(e.getBoundingClientRect().right));
          // Цели нажатия: элементы управления (не ссылки внутри текста абзаца)
          const small = [...document.querySelectorAll('a[href], button, summary, input:not([type=hidden]), select, textarea')].filter(e => {
            const b = e.getBoundingClientRect(); if (b.width === 0 || b.height === 0) return false;
            const cs = getComputedStyle(e);
            if (cs.visibility === 'hidden') return false;
            if (e.closest('.skip-link, .visually-hidden')) return false;
            const closed = e.closest('details:not([open])'); if (closed && e.tagName !== 'SUMMARY') return false; // не видно
            if (e.tagName === 'SUMMARY' && e.parentElement.closest('details:not([open])')) return false;
            if (e.matches('input[type=radio], input[type=checkbox]') && e.closest('label')) {
              const l = e.closest('label').getBoundingClientRect(); return l.height < 43.5;   // нажимается вся строка
            }
            if (cs.display === 'inline' && e.closest('p, li, dd, td, blockquote, .norm__body, .search-results__snippet, .note, figcaption')) return false;
            return b.height < 43.5 || b.width < 43.5;
          }).slice(0, 10).map(e => { const b = e.getBoundingClientRect(); return label(e) + ' ' + Math.round(b.width) + '×' + Math.round(b.height); });
          const visible = e => !!e && e.getBoundingClientRect().height > 0 && getComputedStyle(e).visibility !== 'hidden';
          const home = visible(document.querySelector('a.brand'));
          const up = visible(document.querySelector('a.trail__up')) || visible(document.querySelector('.back-link a'));
          return { overflow, wide, small, home, up };
        }
        """;

    private sealed record Check(int Overflow, string[] Wide, string[] Small, bool Home, bool Up);

    [E2EFact]
    public async Task Main_pages_on_phone_widths_and_themes()
    {
        var axePath = Environment.GetEnvironmentVariable("GESETZPORTAL_AXE_JS");
        var axe = axePath is not null && File.Exists(axePath) ? await File.ReadAllTextAsync(axePath) : null;
        var outDir = Environment.GetEnvironmentVariable("GESETZPORTAL_AUDIT_OUT");
        if (outDir is not null) Directory.CreateDirectory(outDir);

        var problems = new List<string>();
        var report = new StringBuilder("| Язык | Тема | Ширина | Страница | Замечания |\n|---|---|---|---|---|\n");
        var runs = 0;
        foreach (var scheme in new[] { ColorScheme.Light, ColorScheme.Dark })
        foreach (var width in new[] { 360, 390 })
        {
            await using var context = await site.Browser.NewContextAsync(new()
            {
                ViewportSize = new() { Width = width, Height = 800 }, DeviceScaleFactor = 1, IsMobile = true, HasTouch = true,
                Locale = "ru-RU", ColorScheme = scheme,
            });
            var page = await context.NewPageAsync();
            foreach (var lang in new[] { "ru", "de" })
            foreach (var (name, path) in Pages(lang))
            {
                runs++;
                // Поиск ограничен 30 запросами в минуту с адреса (D30), а обход открывает страницы поиска чаще (с переадресацией —
                // ~40 за прогон): при ответе 429 — подождать минуту и повторить, это защита сайта, не ошибка страницы
                for (var attempt = 0; ; attempt++)
                {
                    var response = await page.GotoAsync(site.BaseUrl + path);
                    if (response?.Status != 429 || attempt == 2) break;
                    await Task.Delay(TimeSpan.FromSeconds(61));
                }
                await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
                var j = await page.EvaluateAsync<JsonElement>(CheckScript, false);
                string[] Strings(string n) => [.. j.GetProperty(n).EnumerateArray().Select(e => e.GetString()!)];
                var c = new Check(j.GetProperty("overflow").GetInt32(), Strings("wide"), Strings("small"),
                    j.GetProperty("home").GetBoolean(), j.GetProperty("up").GetBoolean());
                var found = new List<string>();
                if (c.Overflow > 1) found.Add($"шире экрана на {c.Overflow} px: {string.Join("; ", c.Wide)}");
                if (c.Small.Length > 0) found.Add("меньше 44 px: " + string.Join("; ", c.Small));
                if (!c.Home) found.Add("нет видимой ссылки на главную (название сайта)");
                if (path != $"/{lang}" && !c.Up) found.Add("нет ссылки «на уровень выше» (‹ …)");
                // Меню, поиск и языки в шапке — открытыми (на телефоне это панели под кнопками «Поиск» и «Меню»)
                var panels = await page.EvaluateAsync<JsonElement>(CheckScript, true);
                var panelSmall = panels.GetProperty("small").EnumerateArray().Select(e => e.GetString()!).Except(c.Small).ToList();
                if (panelSmall.Count > 0) found.Add("в открытом меню меньше 44 px: " + string.Join("; ", panelSmall));
                if (panels.GetProperty("overflow").GetInt32() > 1) found.Add("открытое меню шире экрана");
                if (axe is not null)
                {
                    await page.EvaluateAsync(axe);
                    var violations = await page.EvaluateAsync<JsonElement>("""
                        () => axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'] } })
                          .then(r => r.violations.map(v => v.id + ' (' + v.nodes.length + '): ' + v.nodes.slice(0, 3).map(n => n.target.join(' ')).join(', ')))
                        """);
                    found.AddRange(violations.EnumerateArray().Select(v => "axe " + v.GetString()));
                }
                var theme = scheme == ColorScheme.Dark ? "тёмная" : "светлая";
                report.Append($"| {lang} | {theme} | {width} | {name} `{path}` | {(found.Count == 0 ? "—" : string.Join("<br>", found))} |\n");
                // GESETZPORTAL_AUDIT_SHOTS=all — снимки всех страниц (для «до/после»), иначе — только с замечаниями
                var shotAll = Environment.GetEnvironmentVariable("GESETZPORTAL_AUDIT_SHOTS") == "all";
                if (found.Count == 0 && !(shotAll && outDir is not null)) continue;
                if (found.Count > 0) problems.Add($"{lang} {theme} {width} {name} ({path}): {string.Join(" | ", found)}");
                if (outDir is not null)
                {
                    await page.ReloadAsync(); // снимок — без открытых панелей
                    await page.ScreenshotAsync(new() { Path = Path.Combine(outDir, $"{lang}-{(scheme == ColorScheme.Dark ? "dark" : "light")}-{width}-{Slug(name)}.png") });
                    if (shotAll && name == "главная")
                        await page.Locator(".site-footer").ScreenshotAsync(new() { Path = Path.Combine(outDir, $"{lang}-{(scheme == ColorScheme.Dark ? "dark" : "light")}-{width}-подвал.png") });
                }
            }
        }
        if (outDir is not null)
            await File.WriteAllTextAsync(Path.Combine(outDir, "audit.md"),
                $"Прогонов: {runs}; axe-core: {(axe is null ? "не задан — контраст не проверялся" : "да")}; с замечаниями: {problems.Count}\n\n{report}");
        Assert.True(problems.Count == 0, $"Замечаний: {problems.Count}\n" + string.Join("\n", problems.Take(40)));
    }

    private static string Slug(string name) => string.Concat(name.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-'));
}
