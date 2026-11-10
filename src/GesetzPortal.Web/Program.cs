using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using GesetzPortal.Ai;
using GesetzPortal.Ai.Consultation;
using GesetzPortal.Ai.Search;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure;
using GesetzPortal.Infrastructure.Search;
using GesetzPortal.Web.Components;
using GesetzPortal.Web.Consultation;
using GesetzPortal.Web.Localization;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

// Только серверный рендеринг (и потоковый вывод): интерактивных компонентов нет, поэтому концентратор /_blazor не
// подключается — меньше открытых точек (проверка безопасности 08.11.2026)
builder.Services.AddRazorComponents();

// База данных (PostgreSQL + pgvector) и чтение законов
// Своё соединение с базой у каждого компонента (W12): Blazor строит макет и страницу одновременно, а один DbContext
// не допускает двух запросов сразу — раньше это давало «A second operation was started on this context instance»
builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("Default"), ServiceLifetime.Transient);
builder.Services.AddLawReading(ServiceLifetime.Transient);
builder.Services.AddLawSearch(builder.Configuration.GetSection(EmbeddingOptions.Section).Get<EmbeddingOptions>(),
    builder.Configuration.GetSection(SearchOptions.Section).Get<SearchOptions>(), ServiceLifetime.Transient);
// Прогрев модели векторов при запуске (06.11.2026): первый поиск не ждёт загрузки bge-m3; в фоне, запуск не задерживает
builder.Services.AddHostedService<GesetzPortal.Web.Search.EmbeddingWarmup>();
// Прогрев индексов поиска в базе (D49a; включается настройкой Search:PrewarmOnStart — на сервере)
builder.Services.AddHostedService<GesetzPortal.Web.Search.DatabaseWarmup>();
// Переписывание вопроса перед поиском (S8): модель — секция "QueryRewrite", "Off" — выключено
builder.Services.AddQueryRewrite(builder.Configuration.GetSection(QueryRewriteOptions.Section).Get<QueryRewriteOptions>());

// Консультация «Frage zum Bundesrecht» (C11): модель — секция "Consultation" (для разработки — gemma локально),
// страница и ограничение числа вопросов — секция "QuestionPage"
var consultationOptions = builder.Configuration.GetSection(ConsultationOptions.Section).Get<ConsultationOptions>() ?? new ConsultationOptions();
// У себя (Development) — бесплатная gemma; платная модель — только явным флагом и с дневным пределом (владелец 08.11.2026)
if (builder.Environment.IsDevelopment() && consultationOptions.Provider.Equals("Anthropic", StringComparison.OrdinalIgnoreCase)
    && (!consultationOptions.PaidModelConfirmed || consultationOptions.DailyBudgetUsd <= 0))
    throw new InvalidOperationException(
        "Консультация у себя — платная модель Anthropic без явного включения. Это платно: запустите с " +
        "--Consultation:PaidModelConfirmed=true и --Consultation:DailyBudgetUsd=<предел в $> или уберите Consultation:Provider=Anthropic (по умолчанию — бесплатная gemma).");
builder.Services.AddConsultation(consultationOptions, ServiceLifetime.Transient);
var questionPage = builder.Configuration.GetSection(QuestionPageOptions.Section).Get<QuestionPageOptions>() ?? new QuestionPageOptions();
builder.Services.AddSingleton(questionPage);
builder.Services.AddSingleton(builder.Configuration.GetSection(TopicPageOptions.Section).Get<TopicPageOptions>() ?? new TopicPageOptions());
builder.Services.AddSingleton(builder.Configuration.GetSection(GesetzPortal.Web.Learning.LearningOptions.Section).Get<GesetzPortal.Web.Learning.LearningOptions>()
    ?? new GesetzPortal.Web.Learning.LearningOptions());
builder.Services.AddSingleton(builder.Configuration.GetSection(GesetzPortal.Web.Learning.LettersOptions.Section).Get<GesetzPortal.Web.Learning.LettersOptions>()
    ?? new GesetzPortal.Web.Learning.LettersOptions());
// Impressum и Datenschutz (шаг b выходных 07.11.2026) — черновики, на запущенном сайте выключены
builder.Services.AddSingleton(builder.Configuration.GetSection(GesetzPortal.Web.Legal.LegalPagesOptions.Section).Get<GesetzPortal.Web.Legal.LegalPagesOptions>()
    ?? new GesetzPortal.Web.Legal.LegalPagesOptions());
// Платные пакеты (шаг h): цены и тексты — packages.json; оплата — только тестовый банк, письма — только в журнал
var packageOptions = builder.Configuration.GetSection(GesetzPortal.Web.Packages.PackageOptions.Section).Get<GesetzPortal.Web.Packages.PackageOptions>()
    ?? new GesetzPortal.Web.Packages.PackageOptions();
// Не только Production: любой режим, кроме Development (Staging и т. п.), — заглушки почты и оплаты недопустимы
// (проверка безопасности 08.11.2026)
if (packageOptions.Enabled && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("Packages:Enabled не в режиме Development: нет почтового и платёжного сервиса (только заглушки) и нет заключения юриста — выключите.");
builder.Services.AddSingleton(packageOptions);
builder.Services.AddSingleton(GesetzPortal.Infrastructure.Packages.PackageOffer.Load());
builder.Services.AddSingleton(GesetzPortal.Infrastructure.Packages.AnswerExamples.Load());
builder.Services.AddTransient<GesetzPortal.Infrastructure.Packages.CreditLedger>();
// Аккаунты (D73): ASP.NET Core Identity — регистрация с подтверждением адреса, вход по паролю, сброс пароля; неподтверждённые
// регистрации удаляются через 7 дней (фоновая очистка — только при включённых пакетах)
var accountOptions = builder.Configuration.GetSection(GesetzPortal.Web.Accounts.AccountOptions.Section).Get<GesetzPortal.Web.Accounts.AccountOptions>()
    ?? new GesetzPortal.Web.Accounts.AccountOptions();
GesetzPortal.Web.Accounts.AccountSetup.Add(builder, accountOptions);
if (packageOptions.Enabled) builder.Services.AddHostedService<GesetzPortal.Web.Accounts.AccountCleanupService>();
// «Дела» (Q28): вопрос и уточнения; удаление по сроку — фоновая очистка (только при включённых пакетах)
builder.Services.AddTransient<GesetzPortal.Infrastructure.Cases.CaseStore>();
if (packageOptions.Enabled) builder.Services.AddHostedService<GesetzPortal.Web.Cases.CaseCleanupService>();
// Почта (аккаунты, шаг 1, 10.11.2026): только служебные письма; у себя их ловит Mailpit (docker-compose.yml, Mail:Host),
// без почтового сервера — письмо не отправляется (в журнал — только вид письма, без адреса и ссылки)
var mailOptions = builder.Configuration.GetSection(GesetzPortal.Infrastructure.Mail.MailOptions.Section).Get<GesetzPortal.Infrastructure.Mail.MailOptions>()
    ?? new GesetzPortal.Infrastructure.Mail.MailOptions();
builder.Services.AddSingleton(mailOptions);
if (mailOptions.Host is { Length: > 0 })
    builder.Services.AddSingleton<GesetzPortal.Infrastructure.Mail.IMailSender, GesetzPortal.Infrastructure.Mail.SmtpMailSender>();
else
    builder.Services.AddSingleton<GesetzPortal.Infrastructure.Mail.IMailSender, GesetzPortal.Infrastructure.Mail.LogOnlyMailSender>();
builder.Services.AddSingleton<GesetzPortal.Web.Mail.MailQueue>();
builder.Services.AddHostedService<GesetzPortal.Web.Mail.MailQueueWorker>();
builder.Services.AddSingleton<GesetzPortal.Web.Mail.MailComposer>();
builder.Services.AddSingleton<GesetzPortal.Web.Mail.MailOutbox>();
builder.Services.AddSingleton<GesetzPortal.Infrastructure.Packages.IPackageMailer, GesetzPortal.Web.Mail.QueuedPackageMailer>();
builder.Services.AddSingleton<GesetzPortal.Infrastructure.Packages.IPaymentProvider, GesetzPortal.Infrastructure.Packages.TestPaymentProvider>();
// Редакционная проверка и сообщения об ошибках для владельца (D46) — только локально, файлы репозитория
var editorialOptions = builder.Configuration.GetSection(GesetzPortal.Web.Editorial.EditorialOptions.Section).Get<GesetzPortal.Web.Editorial.EditorialOptions>()
    ?? new GesetzPortal.Web.Editorial.EditorialOptions();
builder.Services.AddSingleton(editorialOptions);
var editorialStore = (editorialOptions.RepositoryPath is { Length: > 0 } configuredRoot ? configuredRoot
        : GesetzPortal.Infrastructure.Editorial.EditorialStore.FindRepositoryRoot(builder.Environment.ContentRootPath)) is { } repoRoot
        ? new GesetzPortal.Infrastructure.Editorial.EditorialStore(repoRoot) : null;
// Суммы и ставки (D69): раз в час сверка с законами; у текстов с цифрой «проверить» пометка «проверено редакцией» снимается
builder.Services.AddSingleton<GesetzPortal.Web.Editorial.FigureFlags>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<GesetzPortal.Web.Editorial.FigureFlags>());
builder.Services.AddSingleton(sp => new GesetzPortal.Web.Editorial.EditorialRepository(editorialStore)
{
    FlaggedTexts = sp.GetRequiredService<GesetzPortal.Web.Editorial.FigureFlags>().FlaggedTexts,
});
builder.Services.AddSingleton<QuestionRateLimiter>();
// Поиск по короткой ссылке (D24): вопрос — только в памяти сервера, недолго; отдельный кэш с пределом размера
// Ответ того, кто не вошёл, — до входа (уточнение, 09.11.2026): только в памяти, час
builder.Services.AddSingleton(new GesetzPortal.Web.Cases.PendingAnswers(new Microsoft.Extensions.Caching.Memory.MemoryCache(
    new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions { SizeLimit = 5_000 })));
builder.Services.AddSingleton(new SearchQueryStore(new Microsoft.Extensions.Caching.Memory.MemoryCache(
    new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions { SizeLimit = 20_000 })));
builder.Services.AddSingleton<ErrorReportLimiter>();
// «Не нашли? Отправить вопрос» (Q26): только у себя; на сервере — после юриста (E2)
builder.Services.AddSingleton(builder.Configuration.GetSection(MissedQueryOptions.Section).Get<MissedQueryOptions>() ?? new MissedQueryOptions());
builder.Services.AddSingleton<MissedQueryLimiter>();
// Поисковики (D33): по умолчанию — запрет индексации (сайт не запущен)
var seo = builder.Configuration.GetSection(SeoOptions.Section).Get<SeoOptions>() ?? new SeoOptions();
builder.Services.AddSingleton(seo);
// Защита от ботов (D30): ограничение частоты поиска и «Сообщить об ошибке» по IP — только счётчик в памяти
SecurityHeaders.AddRateLimits(builder.Services, accountOptions);
// Сжатие страниц (D32): оглавление BGB — 1 МБ HTML; на сервере сжимает и Caddy, здесь — на случай работы без него.
// Секретов в страницах рядом с введённым текстом нет (форма консультации на сервере выключена) — риск BREACH не возникает.
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
});
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProviderOptions>(o => o.Level = System.IO.Compression.CompressionLevel.Fastest);
// HSTS: год, без поддоменов и без preload — домен ещё не выбран (D30, решил сам)
builder.Services.AddHsts(options => { options.MaxAge = TimeSpan.FromDays(365); options.IncludeSubDomains = false; });
builder.Services.AddSingleton<SiteFacts>();

// Видимые языки (L2): на запущенном сайте — только проверенные переводы интерфейса
builder.Services.AddSingleton(new VisibleLanguages(
    builder.Configuration.GetSection(SiteOptions.Section).Get<SiteOptions>() ?? new SiteOptions()));

// HTML без лишних сущностей: кириллица и умляуты выводятся как есть (страницы на ~30 % меньше)
builder.Services.AddWebEncoders(options => options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

// Строки интерфейса: Resources/SharedResource*.resx
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

var app = builder.Build();
// Какая модель отвечает на вопросы — видно в окне сайта при запуске (бесплатно или платно)
app.Logger.LogInformation("Консультация отвечает: {Provider} {Model} — {Cost}", consultationOptions.Provider, consultationOptions.Model,
    consultationOptions.Provider.Equals("Anthropic", StringComparison.OrdinalIgnoreCase)
        ? $"ПЛАТНО, предел ${consultationOptions.DailyBudgetUsd} в день" : "бесплатно (локально)");

// За прокси-сервером (Caddy на том же сервере) — настоящий адрес посетителя и https
SecurityHeaders.UseForwardedHeaders(app);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
// Заголовки безопасности: CSP, nosniff, запрет встраивания и др. (D30)
SecurityHeaders.Use(app);
app.UseResponseCompression();
// Шрифты (D32): имя файла меняется вместе с содержимым — кэш на год
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/fonts"))
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return Task.CompletedTask;
        });
    await next();
});
app.UseRateLimiter();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// На сервере — только https. Локально сайт работает по http (профиль "http"), перенаправление не нужно.
if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();

// Конфиденциальность поиска (решение владельца 03.11.2026): вопрос из адреса страницы (?q=…) не должен попадать в журналы.
// Браузер передаёт прежний адрес в заголовке Referer при переходе со страницы поиска на норму, а журналы прокси-сервера
// его записывают; strict-origin — только адрес сайта, без пути и вопроса (и для своих страниц, и для чужих).
app.Use(async (context, next) =>
{
    context.Response.Headers["Referrer-Policy"] = "strict-origin";
    await next();
});

// Адрес скрытого языка ("/uk/…") — та же страница по-немецки
var visible = app.Services.GetRequiredService<VisibleLanguages>();
// robots.txt, sitemap, X-Robots-Tag (D33)
Seo.Map(app, seo, visible);
app.Use(async (context, next) =>
{
    if (visible.RedirectFor(context.Request.Path.Value ?? "", context.Request.QueryString.Value) is { } target)
    {
        context.Response.Redirect(target);
        return;
    }
    await next();
});

// Язык страницы — из первого сегмента адреса ("/ru/…"); без него — немецкий
var cultures = SupportedLanguages.All.Select(l => CultureInfo.GetCultureInfo(l.Code)).ToList();
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(SupportedLanguages.German.Code),
    SupportedCultures = cultures,
    SupportedUICultures = cultures,
    RequestCultureProviders = [new PathCultureProvider()],
});

// Кто вошёл — cookie входа Identity (D73); до проверки форм и страниц
app.UseAuthentication();
app.UseAntiforgery();

app.MapStaticAssets();

// Страница консультации выключена (QuestionPage:Enabled, на запущенном сайте) или язык неизвестен — «не найдено» сразу,
// до Blazor: у страницы потоковый вывод (StreamRendering), и NotFound() из её кода давал ошибку 500
// («The renderer does not have a component with ID …»)
app.Use(async (context, next) =>
{
    var segments = (context.Request.Path.Value ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries);
    // Регистр букв не важен: маршруты Blazor его не различают (/de/Frage — та же страница; проверка безопасности 08.11.2026)
    var section = segments.Length >= 2 ? segments[1].ToLowerInvariant() : "";
    // Пакеты, вход, аккаунт и «дела» выключены (на сервере) — тоже 404 здесь: у страницы дела потоковый вывод
    if ((section is "konto" or "pakete" or "konto-aktion") && !packageOptions.Enabled)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    if (segments.Length == 2 && section == "frage" && (!questionPage.Enabled || !SupportedLanguages.IsSupported(segments[0])))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    // Аккаунт, дела, вопрос и результаты поиска — не в кэш браузера: на общем компьютере после «Выйти» кнопка «Назад»
    // не покажет чужой вопрос (проверка безопасности 08.11.2026)
    if (section is "konto" or "frage" or "suche" or "nachfrage" or "frage-senden") context.Response.Headers.CacheControl = "no-store";
    await next();
});

// Корень сайта (главная): язык, выбранный посетителем раньше; иначе язык браузера (Accept-Language); иначе немецкий
app.MapGet("/", (HttpContext context) =>
{
    var chosen = SiteCookies.ChosenLanguage(context);
    var language = (chosen is not null && visible.IsVisible(chosen) ? chosen : null)
        ?? visible.BestMatch(context.Request.Headers.AcceptLanguage.ToString())
        ?? SupportedLanguages.German;
    return Results.Redirect($"/{language.Code}");
});

// Выбор языка в переключателе: запомнить и открыть ту же страницу на этом языке
app.MapGet("/sprache/{code}", (string code, string? zurueck, HttpContext context) =>
{
    if (!SupportedLanguages.TryGet(code, out var language) || !visible.IsVisible(language)) return Results.NotFound();
    SiteCookies.Remember(context, SiteCookies.Language, language.Code);
    return Results.Redirect(SiteLanguage.SwitchTo(language, SiteCookies.LocalPath(zurueck)));
});

// Поиск (D24): вопрос приходит формой (POST), не в адресе; сайт открывает результаты по короткой ссылке со случайным
// номером. Защита от подделки формы не нужна: поиск ничего не меняет, кроме записи в памяти на час.
app.MapPost("/{lang}/suchen", async (string lang, HttpContext context, SearchQueryStore store) =>
{
    if (!SupportedLanguages.IsSupported(lang)) return Results.NotFound();
    var form = await context.Request.ReadFormAsync();
    var question = form["q"].ToString().Trim();
    if (question.Length == 0) return Results.Redirect($"/{lang}/suche");
    // 303: после POST браузер открывает результаты обычным GET (кнопка «назад» не отправляет форму снова)
    // «Искать точнее» (P9): та же форма с полем genauer=1 — вопрос перепишет модель
    context.Response.Headers.Location = $"/{lang}/suche/{store.Add(question, form["genauer"] == "1")}";
    return Results.StatusCode(StatusCodes.Status303SeeOther);
}).DisableAntiforgery();

// «Сообщить об ошибке»: адрес страницы и текст человека
ErrorReports.Map(app);
MissedQueries.Map(app);
GesetzPortal.Web.Editorial.EditorialAccess.Map(app);
GesetzPortal.Web.Editorial.EditorialAccess.MapMissedQueries(app);
GesetzPortal.Web.Packages.PackageEndpoints.Map(app, packageOptions);
// Просмотр писем с примерными данными — только у себя (Development): /dev/briefe, /dev/briefe/ru/confirm-email
if (app.Environment.IsDevelopment()) GesetzPortal.Web.Mail.MailPreview.Map(app);

// Проверка здоровья (D31): 200 — сайт и база работают, 503 — база недоступна. Для Docker и мониторинга; без подробностей.
app.MapGet("/health", async (GesetzPortal.Infrastructure.Reading.SiteHealth health, HttpContext context) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return await health.DatabaseAvailableAsync(context.RequestAborted)
        ? Results.Text("ok", "text/plain")
        : Results.Text("database unavailable", "text/plain", statusCode: StatusCodes.Status503ServiceUnavailable);
});

app.MapRazorComponents<App>();

app.Run();

/// <summary>Для автоматических проверок в браузере (WebApplicationFactory, тесты E2E).</summary>
public partial class Program;
