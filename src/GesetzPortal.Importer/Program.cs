using GesetzPortal.Importer;
using GesetzPortal.Infrastructure;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("Default"));
builder.Services.AddLawImport();
builder.Services.Configure<ImportOptions>(builder.Configuration.GetSection(ImportOptions.Section));
builder.Services.AddHostedService<ImportWorker>();

var host = builder.Build();
host.Run();
