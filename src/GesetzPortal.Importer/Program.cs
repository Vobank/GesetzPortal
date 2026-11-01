using GesetzPortal.Importer;
using GesetzPortal.Infrastructure;
using GesetzPortal.Infrastructure.Search;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("Default"));
builder.Services.AddLawImport();
builder.Services.AddLawSearch(builder.Configuration.GetSection(EmbeddingOptions.Section).Get<EmbeddingOptions>(),
    builder.Configuration.GetSection(SearchOptions.Section).Get<SearchOptions>());
builder.Services.Configure<ImportOptions>(builder.Configuration.GetSection(ImportOptions.Section));
builder.Services.AddHostedService<ImportWorker>();

var host = builder.Build();
host.Run();
