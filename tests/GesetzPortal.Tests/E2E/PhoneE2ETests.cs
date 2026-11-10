using System.Text.RegularExpressions;
using GesetzPortal.Infrastructure.Learning;
using GesetzPortal.Infrastructure.Letters;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace GesetzPortal.Tests.E2E;

/// <summary>
/// Проверки в настоящем браузере на ширине телефона (задание владельца 05.11.2026, пункт 5). Запускаются по требованию —
/// нужны база с законами (Docker) и Ollama с bge-m3 (поиск по смыслу); браузер — установленный Google Chrome:
/// <code>
/// $env:GESETZPORTAL_E2E = "1"
/// dotnet test GesetzPortal.slnx --filter Category=E2E
/// </code>
/// Сайт поднимается внутри теста (WebApplicationFactory + Kestrel, режим Development), запущенный сайт не нужен и не трогается.
/// </summary>
public sealed class E2EFactAttribute : FactAttribute
{
    public E2EFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_E2E") != "1")
            Skip = "Проверки в браузере: нужны база, Ollama и Chrome (GESETZPORTAL_E2E=1).";
    }
}

/// <summary>Сайт на свободном порту и Chrome без окна — один раз на все проверки.</summary>
public sealed class SiteFixture : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;
    private IPlaywright? _playwright;

    public IBrowser Browser { get; private set; } = null!;
    public string EditorialRoot { get; private set; } = "";
    public string BaseUrl { get; private set; } = "";

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable("GESETZPORTAL_E2E") != "1") return;
        // Редакционная проверка пишет файлы репозитория — в проверках вместо него временная папка с пустым реестром (D46)
        EditorialRoot = Path.Combine(Path.GetTempPath(), "gp-e2e-editorial-" + Guid.NewGuid().ToString("N"));
        var registry = Path.Combine(EditorialRoot, "src", "GesetzPortal.Infrastructure", "Editorial");
        Directory.CreateDirectory(registry);
        File.WriteAllText(Path.Combine(registry, "editorial-reviews.json"), "{ \"reviews\": [] }");
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Editorial:RepositoryPath", EditorialRoot)
            // Страница вопроса — только из остатка пакета (шаг h): так проверяется связь с пакетами
            .UseSetting("Packages:QuestionsNeedCredits", "true")
            // Попыток входа и писем на адрес — сколько нужно проверкам (на сайте — 10 сразу и 5 писем в час, D73)
            .UseSetting("Accounts:AttemptsBurst", "1000")
            .UseSetting("Accounts:MailsPerAddressPerHour", "1000")
            // Все письма сайта (подтверждение адреса, сброс пароля, отзыв договора) — в память проверки, а не в Mailpit
            .ConfigureTestServices(s => s.AddSingleton<GesetzPortal.Infrastructure.Mail.IMailSender>(Mail))
            // GESETZPORTAL_E2E_LOG=<файл> — журнал сайта во время проверок (поиск причины сбоя)
            .ConfigureLogging(l =>
            {
                if (Environment.GetEnvironmentVariable("GESETZPORTAL_E2E_LOG") is { Length: > 0 } file)
                    l.AddProvider(new FileLoggerProvider(file));
            }));
        _factory.UseKestrel(0);
        _factory.StartServer();
        var addresses = _factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
        BaseUrl = addresses.First(a => a.StartsWith("http://", StringComparison.Ordinal)).TrimEnd('/');
        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new() { Channel = "chrome", Headless = true });
    }

    /// <summary>Телефон: 390 × 844 CSS-пикселей, касания, светлая тема.</summary>
    public async Task<IPage> PhoneAsync(ColorScheme scheme = ColorScheme.Light)
    {
        var context = await Browser.NewContextAsync(new()
        {
            ViewportSize = new() { Width = 390, Height = 844 }, DeviceScaleFactor = 2, IsMobile = true, HasTouch = true,
            Locale = "ru-RU", ColorScheme = scheme,
        });
        return await context.NewPageAsync();
    }

    /// <summary>Настройки пакетов запущенного в проверке сайта (проверки одной коллекции идут по очереди — можно менять на время).</summary>
    public GesetzPortal.Web.Packages.PackageOptions Packages => _factory!.Services.GetRequiredService<GesetzPortal.Web.Packages.PackageOptions>();

    /// <summary>Письма, «отправленные» сайтом во время проверок.</summary>
    public CapturingMailSender Mail { get; } = new();

    public sealed class CapturingMailSender : GesetzPortal.Infrastructure.Mail.IMailSender
    {
        public System.Collections.Concurrent.ConcurrentQueue<GesetzPortal.Infrastructure.Mail.OutgoingMail> Sent { get; } = new();

        public Task SendAsync(GesetzPortal.Infrastructure.Mail.OutgoingMail mail, CancellationToken ct)
        {
            Sent.Enqueue(mail);
            return Task.CompletedTask;
        }

        /// <summary>Последнее письмо вида <paramref name="kind"/> на адрес (письма уходят из очереди в фоне — ждём до 10 с).</summary>
        public async Task<GesetzPortal.Infrastructure.Mail.OutgoingMail> WaitForAsync(string to, string kind, int count = 1)
        {
            for (var i = 0; i < 100; i++)
            {
                var found = Sent.Where(m => m.To == to && m.Kind == kind).ToList();
                if (found.Count >= count) return found[^1];
                await Task.Delay(100);
            }
            throw new Xunit.Sdk.XunitException($"Письмо «{kind}» на {to} не пришло. Пришли: " + string.Join(", ", Sent.Select(m => $"{m.Kind}→{m.To}")));
        }

        /// <summary>Ссылка из письма (кнопка — первая ссылка в тексте письма).</summary>
        public async Task<string> LinkAsync(string to, string kind, int count = 1) =>
            Regex.Match((await WaitForAsync(to, kind, count)).Text, @"https?://\S+").Value;

        public int Count(string to, string kind) => Sent.Count(m => m.To == to && m.Kind == kind);
    }

    /// <summary>Пароль тестовых аккаунтов: длинный и не из списка частых.</summary>
    public const string TestPassword = "Lindenbaum-Sommerwiese-42";

    /// <summary>Регистрация и подтверждение адреса через страницы сайта (D73) — после этого аккаунт вошёл.</summary>
    public async Task SignUpAsync(IPage page, string email, string lang = "ru")
    {
        await page.GotoAsync(BaseUrl + $"/{lang}/konto/registrieren");
        await page.FillAsync("#email", email);
        await page.FillAsync("#password", TestPassword);
        await page.ClickAsync(".account-form button[type=submit]");
        await page.WaitForURLAsync(new Regex("gesendet=1"));
        await ConfirmAsync(page, email);
    }

    /// <summary>Открыть ссылку из письма «Подтвердите адрес» и нажать «Подтвердить адрес».</summary>
    public async Task ConfirmAsync(IPage page, string email)
    {
        await page.GotoAsync(await Mail.LinkAsync(email, GesetzPortal.Web.Mail.AccountMails.ConfirmEmail));
        await page.ClickAsync(".account-form button[type=submit]");
        await page.WaitForURLAsync(u => !u.Contains("/konto/bestaetigen", StringComparison.Ordinal));
    }

    /// <summary>Убрать из локальной базы всё, что создала проверка пакетов (аккаунт по номеру).</summary>
    public Task<int> DeleteTestAccountAsync(Guid accountId) => WithDbAsync(async db =>
    {
        var n = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ExecuteDeleteAsync(db.CreditEntries.Where(e => e.AccountId == accountId));
        n += await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ExecuteDeleteAsync(db.PackageOrders.Where(o => o.AccountId == accountId));
        n += await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ExecuteDeleteAsync(db.Users.Where(a => a.Id == accountId));
        return n;
    });

    /// <summary>Тестовый аккаунт по адресу (если проверка упала до получения номера) — убрать целиком.</summary>
    public async Task DeleteTestAccountAsync(string email)
    {
        if (await AccountIdAsync(email) is { } id) await DeleteTestAccountAsync(id);
    }

    public Task<Guid?> AccountIdAsync(string email) => WithDbAsync(db =>
        Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
            db.Users.Where(a => a.Email == email).Select(a => (Guid?)a.Id)));

    /// <summary>Начало текста тестовых сообщений об ошибке — по нему проверки убирают их из базы.</summary>
    public const string TestReportPrefix = "[E2E] ";

    private async Task<T> WithDbAsync<T>(Func<GesetzPortal.Infrastructure.Persistence.GesetzPortalDbContext, Task<T>> action)
    {
        using var scope = _factory!.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<GesetzPortal.Infrastructure.Persistence.GesetzPortalDbContext>());
    }

    /// <summary>Удалить тестовые сообщения «[E2E] …» из локальной базы (и оставшиеся от прежних запусков).</summary>
    public Task<int> DeleteTestReportsAsync() => WithDbAsync(db =>
        Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ExecuteDeleteAsync(
            db.ErrorReports.Where(r => r.Text.StartsWith(TestReportPrefix))));

    public Task<int> CountTestReportsAsync() => WithDbAsync(db =>
        Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
            db.ErrorReports.Where(r => r.Text.StartsWith(TestReportPrefix))));

    /// <summary>Тестовые вопросы «Не нашли? Отправить вопрос» (Q26) «[E2E] …» — убрать из локальной базы.</summary>
    public Task<int> DeleteTestMissedQueriesAsync() => WithDbAsync(db =>
        Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ExecuteDeleteAsync(
            db.MissedQueries.Where(q => q.Text.StartsWith(TestReportPrefix))));

    public Task<int> CountTestMissedQueriesAsync() => WithDbAsync(db =>
        Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
            db.MissedQueries.Where(q => q.Text.StartsWith(TestReportPrefix))));

    public async Task DisposeAsync()
    {
        if (_factory is not null) { await DeleteTestReportsAsync(); await DeleteTestMissedQueriesAsync(); }
        if (Browser is not null) await Browser.CloseAsync();
        _playwright?.Dispose();
        if (_factory is not null) await _factory.DisposeAsync();
        if (Directory.Exists(EditorialRoot)) Directory.Delete(EditorialRoot, recursive: true);
    }
}

[CollectionDefinition("E2E")]
public sealed class E2ECollection : ICollectionFixture<SiteFixture>;

[Collection("E2E")]
[Trait("Category", "E2E")]
public class PhoneE2ETests(SiteFixture site)
{
    private string Url(string path) => site.BaseUrl + path;

    /// <summary>На телефоне страница не прокручивается вбок.</summary>
    private static async Task AssertNoHorizontalScrollAsync(IPage page)
    {
        var overflow = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - window.innerWidth");
        Assert.True(overflow <= 1, $"{page.Url}: страница шире экрана на {overflow} px");
    }

    [E2EFact]
    public async Task Home_question_norms_norm_and_back_to_results()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru"));
        await page.FillAsync("#home-q", "Арендодатель хочет повысить плату за квартиру");
        await page.ClickAsync(".hero__form button[type=submit]");
        await page.WaitForURLAsync(new Regex("/ru/suche"));
        var resultsUrl = page.Url;
        var first = page.Locator("a.search-results__link:visible").First;
        await Assertions.Expect(first).ToBeVisibleAsync();
        var citation = (await first.Locator(".search-results__citation").InnerTextAsync()).Trim();
        await AssertNoHorizontalScrollAsync(page);

        await first.ClickAsync();
        await page.WaitForURLAsync(new Regex("/ru/gesetze/"));
        await Assertions.Expect(page.Locator("h1")).ToContainTextAsync("§");
        Assert.Contains(citation.Split(' ')[1], await page.Locator("h1").InnerTextAsync());
        await AssertNoHorizontalScrollAsync(page);

        await page.GoBackAsync();
        Assert.Equal(resultsUrl, page.Url);
        await Assertions.Expect(page.Locator("a.search-results__link:visible").First).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task Language_switch_on_a_norm_page_keeps_the_norm()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru/gesetze/bgb/535"));
        Assert.Equal("ru", await page.Locator("html").GetAttributeAsync("lang"));
        await page.ClickAsync(".header-toggle--menu summary");
        await page.ClickAsync(".menu-languages a[hreflang=de]");
        await page.WaitForURLAsync(new Regex("/de/gesetze/bgb/535$"));
        Assert.Equal("de", await page.Locator("html").GetAttributeAsync("lang"));
        await Assertions.Expect(page.Locator("h1")).ToContainTextAsync("535");
        await AssertNoHorizontalScrollAsync(page);
    }

    [E2EFact]
    public async Task Law_table_of_contents_opens_a_section_and_a_norm()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru/gesetze/bgb"));
        await AssertNoHorizontalScrollAsync(page);
        // У BGB больше 300 норм — разделы свёрнуты (D12): раскрыть первый и открыть первую норму в нём
        var section = page.Locator(".law-outline details").First;
        await section.Locator("summary").First.ClickAsync();
        var norm = section.Locator(".outline__norm a").First;
        await Assertions.Expect(norm).ToBeVisibleAsync();
        var designation = (await norm.Locator(".outline__desig").InnerTextAsync()).Trim();
        await norm.ClickAsync();
        await page.WaitForURLAsync(new Regex("/ru/gesetze/bgb/"));
        await Assertions.Expect(page.Locator("h1")).ToContainTextAsync(designation);
    }

    [E2EFact]
    public async Task Mock_exam_end_to_end()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru/lernen/einbuergerungstest/pruefung?land=BY"));
        await Assertions.Expect(page.Locator(".learn-exam__question")).ToHaveCountAsync(33);
        await AssertNoHorizontalScrollAsync(page);
        // Верные ответы по каталогу: 30 вопросов — правильно, 3 — неправильно (зачёт — от 17)
        var sheet = await page.Locator("input[name=blatt]").GetAttributeAsync("value");
        var questions = TestExam.Parse(EinbuergerungstestCatalog.Load().ById, sheet!)!;
        for (var i = 0; i < questions.Count; i++)
        {
            var answer = questions[i].Answer!.Value;
            var chosen = i < 30 ? answer : (answer + 1) % 4;
            await page.Locator($"input[name=a{i}][value='{chosen}']").CheckAsync();
        }
        await page.ClickAsync("#exam-form button[type=submit]");
        await page.WaitForURLAsync(new Regex("/pruefung/auswertung"));
        var verdict = page.Locator(".learn-verdict--exam");
        await Assertions.Expect(verdict).ToHaveClassAsync(new Regex("is-correct"));
        await Assertions.Expect(verdict).ToContainTextAsync("30");
        await AssertNoHorizontalScrollAsync(page);
    }

    [E2EFact]
    public async Task Glossary_letter_navigation_and_entry()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru/glossar"));
        await page.ClickAsync(".alphabet a:text-is('K')");
        await Assertions.Expect(page.Locator("#letter-K")).ToBeInViewportAsync();
        var entry = page.Locator(".glossary__entry", new() { Has = page.Locator("dt:text-is('Kündigung')") });
        await Assertions.Expect(entry.Locator(".glossary__translation")).ToContainTextAsync("расторжение");
        await Assertions.Expect(page.Locator(".status-note").First).ToContainTextAsync("с помощью ИИ");
        await AssertNoHorizontalScrollAsync(page);
    }

    [E2EFact]
    public async Task Term_cards_one_at_a_time_and_progress_kept_in_the_browser()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru/lernen/karten"));
        await Assertions.Expect(page.Locator("[data-card]:visible")).ToHaveCountAsync(1);
        var stats = page.Locator("[data-cards-stats]");
        await Assertions.Expect(stats).ToBeVisibleAsync();
        var first = await page.Locator("[data-card]:visible").GetAttributeAsync("data-card");
        await page.Locator("[data-card]:visible summary").ClickAsync();
        await page.Locator("[data-card]:visible [data-card-answer='1']").ClickAsync();
        var second = await page.Locator("[data-card]:visible").GetAttributeAsync("data-card");
        Assert.NotEqual(first, second);
        // «Ещё не знаю» — карточка уходит в конец очереди этого же раза
        await page.Locator("[data-card]:visible summary").ClickAsync();
        await page.Locator("[data-card]:visible [data-card-answer='0']").ClickAsync();
        await AssertNoHorizontalScrollAsync(page);

        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-card]:visible")).ToHaveCountAsync(1);   // learning.js собрал колоду
        var third = await page.Locator("[data-card]:visible").GetAttributeAsync("data-card");
        Assert.NotEqual(first, third);   // «Знаю» — снова через день, не сегодня
        var saved = await page.EvaluateAsync<string>("() => localStorage.getItem('gp-cards-v1')");
        Assert.Contains(first!, saved);
        Assert.Contains(second!, saved);
    }

    [E2EFact]
    public async Task Editorial_review_mark_reviewed_and_remark()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru/redaktion?art=letter&status=offen"));
        await page.Locator(".editorial-list a").First.ClickAsync();
        await page.WaitForURLAsync(new Regex("/ru/redaktion/text"));
        await Assertions.Expect(page.Locator(".editorial-state-line")).ToContainTextAsync("Не проверено");
        await page.ClickAsync("form[action$='/redaktion/pruefen'] button");
        await Assertions.Expect(page.Locator(".editorial-ok")).ToContainTextAsync("проверено");
        await Assertions.Expect(page.Locator(".editorial-state-line")).ToContainTextAsync("Проверено редакцией");
        // На странице письма — сразу «проверено редакцией <дата>» (локально реестр читается из файла)
        var reviewUrl = page.Url;
        await page.ClickAsync("a:text-is('открыть на сайте')");
        await Assertions.Expect(page.Locator(".status-note")).ToContainTextAsync("проверено редакцией");
        await page.GotoAsync(reviewUrl);
        await page.FillAsync("#remark", "Проверка E2E: замечание");
        await page.ClickAsync("form[action$='/redaktion/bemerkung'] button");
        await Assertions.Expect(page.Locator(".editorial-remarks")).ToContainTextAsync("Проверка E2E: замечание");
        // Записано во временный реестр и файл замечаний, а не в репозиторий
        Assert.Contains("\"kind\": \"letter\"", File.ReadAllText(Path.Combine(site.EditorialRoot, "src", "GesetzPortal.Infrastructure", "Editorial", "editorial-reviews.json")));
        Assert.Contains("Проверка E2E", File.ReadAllText(Path.Combine(site.EditorialRoot, "docs", "editorial", "remarks.json")));
        await AssertNoHorizontalScrollAsync(page);
    }

    // Q26: поиск → «Отправить вопрос» → форма с вписанным вопросом и галочкой согласия → код → у владельца → удалить по коду
    [E2EFact]
    public async Task Missed_question_is_sent_with_consent_and_deleted_by_code()
    {
        var page = await site.PhoneAsync();
        var marker = SiteFixture.TestReportPrefix + "кварцевый дракон плюшевой дипломатии " + Guid.NewGuid().ToString("N")[..6];
        try
        {
            await page.GotoAsync(Url("/ru"));
            await page.FillAsync("#home-q", marker);
            await page.ClickAsync(".hero__form button[type=submit]");
            await page.WaitForURLAsync(new Regex("/ru/suche/"));
            await page.Locator(".search-send a").First.ClickAsync();
            await page.WaitForURLAsync(new Regex("/ru/frage-senden"));
            Assert.Equal(marker, await page.InputValueAsync("#missed-text"));
            await Assertions.Expect(page.Locator("#missed-consent")).Not.ToBeCheckedAsync();   // согласие заранее не стоит
            await AssertNoHorizontalScrollAsync(page);
            await page.CheckAsync("#missed-consent");
            await page.ClickAsync(".report-form button[type=submit]");
            await Assertions.Expect(page.Locator(".report-page__thanks")).ToBeVisibleAsync();
            var code = new Regex("[A-Z2-9]{8}").Match(await page.Locator(".missed-page").InnerTextAsync()).Value;
            Assert.Equal(8, code.Length);
            Assert.Equal(1, await site.CountTestMissedQueriesAsync());

            await page.GotoAsync(Url("/ru/redaktion/fragen"));
            await Assertions.Expect(page.Locator(".editorial-reports li", new() { HasText = marker })).ToContainTextAsync(code);
            await page.FillAsync("input[name=code]", code.ToLowerInvariant()[..4] + "-" + code.ToLowerInvariant()[4..]);
            await page.ClickAsync("form.editorial-filter button[type=submit]");
            await Assertions.Expect(page.Locator(".report-page__thanks")).ToContainTextAsync("удалён");
            Assert.Equal(0, await site.CountTestMissedQueriesAsync());
        }
        finally
        {
            await site.DeleteTestMissedQueriesAsync();
        }
    }

    [E2EFact]
    public async Task Error_reports_filter_by_page_and_mark_resolved()
    {
        var page = await site.PhoneAsync();
        var marker = SiteFixture.TestReportPrefix + Guid.NewGuid().ToString("N")[..8];
        try
        {
            await page.GotoAsync(Url("/ru/fehler?seite=%2Fru%2Fgesetze%2Fbgb%2F573"));
            await page.FillAsync("textarea[name=text]", marker);
            await page.ClickAsync(".report-form button[type=submit]");
            await page.GotoAsync(Url("/ru/redaktion/fehler?seite=%2Fru%2Fgesetze%2Fbgb%2F573&status=offen"));
            var item = page.Locator(".editorial-reports li", new() { HasText = marker });
            await Assertions.Expect(item).ToBeVisibleAsync();
            await item.Locator("button").ClickAsync();
            await Assertions.Expect(page.Locator(".editorial-reports li", new() { HasText = marker })).ToHaveCountAsync(0);
            await page.GotoAsync(Url("/ru/redaktion/fehler?seite=%2Fru%2Fgesetze%2Fbgb%2F573&status=erledigt"));
            await Assertions.Expect(page.Locator(".editorial-reports li", new() { HasText = marker })).ToContainTextAsync("разобрано");
        }
        finally
        {
            // Убрать за собой: тестовое сообщение не остаётся в локальной базе (решение владельца 05.11.2026)
            await site.DeleteTestReportsAsync();
        }
        Assert.Equal(0, await site.CountTestReportsAsync());
    }

    /// <summary>
    /// Юридические страницы (шаг b выходных 07.11.2026): ссылки в подвале, пометка «черновик», места для личных данных —
    /// [Name], [Anschrift], [E-Mail] (личные данные не выдумываем); на русской — ссылка на немецкий текст.
    /// </summary>
    [E2EFact]
    public async Task Legal_pages_from_the_footer_are_drafts_with_placeholders()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru"));
        await page.ClickAsync("footer a[href='/ru/impressum']");
        await page.WaitForURLAsync(new Regex("/ru/impressum$"));
        await Assertions.Expect(page.Locator(".status-note")).ToContainTextAsync("Черновик, не проверено");
        await Assertions.Expect(page.Locator("article")).ToContainTextAsync("[Name]");
        await Assertions.Expect(page.Locator("article")).ToContainTextAsync("[Anschrift]");
        await Assertions.Expect(page.Locator("article")).ToContainTextAsync("[E-Mail]");
        await AssertNoHorizontalScrollAsync(page);
        await page.ClickAsync("article a[href='/de/impressum']");
        await page.WaitForURLAsync(new Regex("/de/impressum$"));
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Impressum");
        await Assertions.Expect(page.Locator(".status-note")).ToContainTextAsync("Entwurf, nicht geprüft");

        await page.ClickAsync("footer a[href='/de/datenschutz']");
        await page.WaitForURLAsync(new Regex("/de/datenschutz$"));
        await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Datenschutzerklärung");
        await Assertions.Expect(page.Locator("article")).ToContainTextAsync("Genauer suchen");
        await AssertNoHorizontalScrollAsync(page);
    }

    [E2EFact]
    public async Task Letter_page_from_the_list_to_a_norm()
    {
        var page = await site.PhoneAsync();
        await page.GotoAsync(Url("/ru/briefe"));
        var first = LetterCatalog.Load().Letters[0];
        await page.ClickAsync($"a[href='/ru/briefe/{first.Key}']");
        await page.WaitForURLAsync(new Regex($"/ru/briefe/{first.Key}$"));
        await Assertions.Expect(page.Locator(".letter-short")).ToContainTextAsync(first.Short.Ru);
        await Assertions.Expect(page.Locator(".letter-sample__part")).ToHaveCountAsync(first.Sample.Count);
        await Assertions.Expect(page.Locator(".status-note")).ToContainTextAsync("Подготовлено с помощью ИИ");
        await AssertNoHorizontalScrollAsync(page);
        await page.Locator(".letter-short .topic-refs a").First.ClickAsync();
        await page.WaitForURLAsync(new Regex("/ru/gesetze/"));
        await Assertions.Expect(page.Locator("h1")).ToContainTextAsync("§");
    }
}

/// <summary>Журнал сайта в файл — только для разбора сбоев проверок в браузере (GESETZPORTAL_E2E_LOG).</summary>
public sealed class FileLoggerProvider(string path) : Microsoft.Extensions.Logging.ILoggerProvider
{
    private readonly object _lock = new();

    public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose() { }

    private void Write(string line)
    {
        lock (_lock) File.AppendAllText(path, line + Environment.NewLine);
    }

    private sealed class FileLogger(FileLoggerProvider owner, string category) : Microsoft.Extensions.Logging.ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => logLevel >= Microsoft.Extensions.Logging.LogLevel.Information;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            owner.Write($"{DateTime.Now:HH:mm:ss.fff} {logLevel} {category}: {formatter(state, exception)}{(exception is null ? "" : Environment.NewLine + exception)}");
        }
    }
}
