using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using GesetzPortal.Core.Localization;
using GesetzPortal.Infrastructure;
using GesetzPortal.Infrastructure.Search;
using GesetzPortal.Web.Components;
using GesetzPortal.Web.Localization;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// База данных (PostgreSQL + pgvector) и чтение законов
builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("Default"));
builder.Services.AddLawReading();
builder.Services.AddLawSearch(builder.Configuration.GetSection(EmbeddingOptions.Section).Get<EmbeddingOptions>());

// HTML без лишних сущностей: кириллица и умляуты выводятся как есть (страницы на ~30 % меньше)
builder.Services.AddWebEncoders(options => options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

// Строки интерфейса: Resources/SharedResource*.resx
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

// На сервере — только https. Локально сайт работает по http (профиль "http"), перенаправление не нужно.
if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();

// Язык страницы — из первого сегмента адреса ("/ru/…"); без него — немецкий
var cultures = SupportedLanguages.All.Select(l => CultureInfo.GetCultureInfo(l.Code)).ToList();
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(SupportedLanguages.German.Code),
    SupportedCultures = cultures,
    SupportedUICultures = cultures,
    RequestCultureProviders = [new PathCultureProvider()],
});

app.UseAntiforgery();

app.MapStaticAssets();

// Корень сайта: переход на язык из настроек браузера (Accept-Language), иначе на немецкий
app.MapGet("/", (HttpContext context) =>
{
    var language = SupportedLanguages.BestMatch(context.Request.Headers.AcceptLanguage.ToString()) ?? SupportedLanguages.German;
    return Results.Redirect($"/{language.Code}/gesetze");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
