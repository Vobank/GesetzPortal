using GesetzPortal.Infrastructure.Gii;
using GesetzPortal.Infrastructure.Glossary;
using GesetzPortal.Infrastructure.Import;
using GesetzPortal.Infrastructure.Persistence;
using GesetzPortal.Infrastructure.Reading;
using GesetzPortal.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pgvector.EntityFrameworkCore;

namespace GesetzPortal.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Подключает базу данных. Вызывается из Web и из Importer.</summary>
    /// <param name="lifetime">
    /// Сколько живёт <see cref="GesetzPortalDbContext"/>. Importer — Scoped (один на закон). Сайт — Transient: Blazor строит
    /// макет (шапку, подвал) и страницу одновременно, а один DbContext не допускает двух запросов сразу; Transient даёт
    /// каждому компоненту своё соединение (решение W12). Службы чтения на сайте — тоже Transient (см. параметры ниже).
    /// </param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string? connectionString,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Не задана строка подключения 'ConnectionStrings:Default'. Проверьте appsettings.Development.json.");

        services.AddDbContext<GesetzPortalDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.UseVector();
                npgsql.MigrationsAssembly(typeof(GesetzPortalDbContext).Assembly.FullName);
            }), lifetime, ServiceLifetime.Singleton);

        services.TryAddSingleton(TimeProvider.System);
        return services;
    }

    /// <summary>Чтение законов для сайта. <paramref name="lifetime"/> — как у DbContext (на сайте — Transient, W12).</summary>
    public static IServiceCollection AddLawReading(this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Scoped)
    {
        services.Add(new ServiceDescriptor(typeof(LawReader), typeof(LawReader), lifetime));
        services.Add(new ServiceDescriptor(typeof(TitleTranslations), typeof(TitleTranslations), lifetime));
        services.TryAddSingleton(TimeProvider.System);
        services.Add(new ServiceDescriptor(typeof(ErrorReportStore), typeof(ErrorReportStore), lifetime));
        services.Add(new ServiceDescriptor(typeof(MissedQueryStore), typeof(MissedQueryStore), lifetime));
        services.Add(new ServiceDescriptor(typeof(SiteHealth), typeof(SiteHealth), lifetime));
        services.Add(new ServiceDescriptor(typeof(SitemapReader), typeof(SitemapReader), lifetime));
        services.AddSingleton<Topics.TopicCatalog>();
        services.Add(new ServiceDescriptor(typeof(Topics.TopicNorms), typeof(Topics.TopicNorms), lifetime));
        return services;
    }

    /// <summary>
    /// Поиск (по словам и по смыслу) и расчёт векторов. <paramref name="options"/> — секция "Embeddings"
    /// из настроек; null — значения по умолчанию (Ollama на 127.0.0.1:11434, bge-m3).
    /// <paramref name="searchOptions"/> — секция "Search" (словарь синонимов); null — по умолчанию.
    /// </summary>
    public static IServiceCollection AddLawSearch(this IServiceCollection services, EmbeddingOptions? options,
        SearchOptions? searchOptions = null, ServiceLifetime lifetime = ServiceLifetime.Scoped)
    {
        options ??= new EmbeddingOptions();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(options);
        services.AddSingleton(searchOptions ?? new SearchOptions());
        services.AddSingleton<SynonymDictionary>();
        services.AddSingleton<IEmbeddingClient>(_ => new OllamaEmbeddingClient(OllamaEmbeddingClient.CreateHttpClient(options), options));
        services.Add(new ServiceDescriptor(typeof(LawSearch), typeof(LawSearch), lifetime));
        services.AddScoped<EmbeddingIndexer>();
        services.AddScoped<TranslatedTitleIndexer>();
        // Сверка сумм и ставок в текстах с законами (D69)
        services.AddScoped<GesetzPortal.Infrastructure.Editorial.FigureCheck>();
        services.AddScoped<GesetzPortal.Infrastructure.Translation.TitleTranslationBackup>();
        // Тема вопроса по смыслу (D37): векторы тем считаются один раз
        services.TryAddSingleton<Topics.TopicCatalog>();
        services.AddSingleton<Topics.TopicMatcher>();
        // Вопросы о праве земель (Q27): темы и порталы 16 земель
        services.TryAddSingleton<LandLawCatalog>();
        services.AddSingleton<LandLawMatcher>();
        return services;
    }

    /// <summary>Импорт законов с gesetze-im-internet.de.</summary>
    public static IServiceCollection AddLawImport(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(_ => new GiiClient(GiiClient.CreateHttpClient()));
        services.AddSingleton(_ => new GesetzPortal.Infrastructure.EurLex.EurLexClient(GesetzPortal.Infrastructure.EurLex.EurLexClient.CreateHttpClient()));
        services.AddScoped<LawImporter>();
        services.AddScoped<GesetzPortal.Infrastructure.EurLex.EurLexUpdater>();
        services.AddScoped<ReferenceResolver>();
        services.AddScoped<LawImportance>();
        services.AddScoped<Areas.LawAreaSync>();
        services.AddScoped<GlossarySync>();
        services.AddScoped<TermGlossarySync>();
        return services;
    }
}
