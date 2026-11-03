using GesetzPortal.Importer;
using GesetzPortal.Infrastructure;
using GesetzPortal.Infrastructure.Search;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("Default"));
builder.Services.AddLawImport();
// Темы (пункт 4.4): проверка связанных норм после импорта
builder.Services.AddLawReading();
builder.Services.AddLawSearch(builder.Configuration.GetSection(EmbeddingOptions.Section).Get<EmbeddingOptions>(),
    builder.Configuration.GetSection(SearchOptions.Section).Get<SearchOptions>());
builder.Services.Configure<ImportOptions>(builder.Configuration.GetSection(ImportOptions.Section));
// Перевод заголовков (Q22): платный API — включается настройкой TitleTranslation:Enabled
builder.Services.AddSingleton(builder.Configuration.GetSection(GesetzPortal.Ai.Translation.TitleTranslationOptions.Section)
    .Get<GesetzPortal.Ai.Translation.TitleTranslationOptions>() ?? new GesetzPortal.Ai.Translation.TitleTranslationOptions());
builder.Services.AddTransient<GesetzPortal.Ai.Translation.TitleTranslationSync>();
builder.Services.AddHostedService<ImportWorker>();

var host = builder.Build();
host.Run();
