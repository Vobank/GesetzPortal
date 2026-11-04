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
        services.AddSingleton<IChatModel>(_ => CreateModel(options));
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

    public static IChatModel CreateModel(ConsultationOptions options) =>
        options.Provider.Trim().ToLowerInvariant() switch
        {
            "ollama" => new OllamaChatModel(OllamaChatModel.CreateHttpClient(options), options),
            "anthropic" => new AnthropicChatModel(options),
            var other => throw new InvalidOperationException(
                $"Неизвестный Consultation:Provider \"{other}\". Допустимо: Ollama, Anthropic."),
        };
}
