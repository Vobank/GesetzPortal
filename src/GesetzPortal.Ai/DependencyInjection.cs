using GesetzPortal.Ai.Consultation;
using GesetzPortal.Ai.Search;
using GesetzPortal.Infrastructure.Glossary;
using GesetzPortal.Infrastructure.Search;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GesetzPortal.Ai;

public static class DependencyInjection
{
    /// <summary>
    /// Консультация. Модель — по настройке <see cref="ConsultationOptions.Provider"/>: "Ollama" (локально,
    /// бесплатно) или "Anthropic" (платный API, ключ GESETZPORTAL_ANTHROPIC_API_KEY — только с согласия владельца).
    /// Нужны AddInfrastructure и AddLawSearch.
    /// </summary>
    public static IServiceCollection AddConsultation(this IServiceCollection services, ConsultationOptions? options,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
    {
        options ??= new ConsultationOptions();
        services.AddSingleton(options);
        services.AddSingleton<IChatModel>(sp => CreateConsultationModel(options, sp.GetService<ILoggerFactory>()));
        services.AddSingleton<TermGlossary>();
        services.Add(new ServiceDescriptor(typeof(ConsultationService), typeof(ConsultationService), lifetime));
        return services;
    }

    /// <summary>
    /// Переписывание вопроса перед поиском (S8). Provider = "Off" — не подключается, поиск только по исходному
    /// вопросу. Подключать после AddLawSearch: поиск получает <see cref="IQueryRewriter"/> из контейнера.
    /// </summary>
    public static IServiceCollection AddQueryRewrite(this IServiceCollection services, QueryRewriteOptions? options)
    {
        options ??= new QueryRewriteOptions();
        services.AddSingleton(options);
        // Фабрикой: чтобы контейнер не подставил модель консультации (IChatModel) вместо своей модели
        if (options.Enabled)
            services.AddSingleton<IQueryRewriter>(sp => new QueryRewriter(options, sp.GetRequiredService<ILogger<QueryRewriter>>()));
        return services;
    }

    /// <summary>
    /// Модель консультации для сайта (шаг f выходных 07.11.2026): основная и (если задана) запасная, у обеих — общий
    /// дневной предел расходов <see cref="ConsultationOptions.DailyBudgetUsd"/>.
    /// </summary>
    public static IChatModel CreateConsultationModel(ConsultationOptions options, ILoggerFactory? loggers = null,
        ConsultationBudget? budget = null, Func<ConsultationOptions, IChatModel>? create = null)
    {
        create ??= CreateModel;
        budget ??= new ConsultationBudget(options.DailyBudgetUsd);
        IChatModel Budgeted(IChatModel m) => new BudgetedChatModel(m, budget,
            options.InputPricePerMTok is { } i && options.OutputPricePerMTok is { } o ? (i, o) : ModelPrices.For(m.Name));

        var primary = Budgeted(create(options));
        if (string.IsNullOrWhiteSpace(options.FallbackModel)) return primary;
        var fallbackOptions = new ConsultationOptions
        {
            Provider = string.IsNullOrWhiteSpace(options.FallbackProvider) ? options.Provider : options.FallbackProvider,
            Model = options.FallbackModel.Trim(),
            Endpoint = options.Endpoint,
            ContextTokens = options.ContextTokens,
            MaxAnswerTokens = options.MaxAnswerTokens,
            Think = options.Think,
            Temperature = options.Temperature,
            KeepAlive = options.KeepAlive,
            Effort = options.Effort,
        };
        return new FallbackChatModel(primary, Budgeted(create(fallbackOptions)), loggers?.CreateLogger<FallbackChatModel>());
    }

    public static IChatModel CreateModel(ConsultationOptions options) =>
        options.Provider.Trim().ToLowerInvariant() switch
        {
            "ollama" => new OllamaChatModel(OllamaChatModel.CreateHttpClient(options), options),
            "anthropic" => new AnthropicChatModel(options),
            var other => throw new InvalidOperationException(
                $"Неизвестный Consultation:Provider \"{other}\". Допустимо: Ollama, Anthropic."),
        };
}
