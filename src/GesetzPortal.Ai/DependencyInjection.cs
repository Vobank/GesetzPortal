using GesetzPortal.Ai.Consultation;
using Microsoft.Extensions.DependencyInjection;

namespace GesetzPortal.Ai;

public static class DependencyInjection
{
    /// <summary>
    /// Консультация. Модель — по настройке <see cref="ConsultationOptions.Provider"/>: "Ollama" (локально,
    /// бесплатно) или "Anthropic" (платный API, ключ ANTHROPIC_API_KEY — только с согласия владельца).
    /// Нужны AddInfrastructure и AddLawSearch.
    /// </summary>
    public static IServiceCollection AddConsultation(this IServiceCollection services, ConsultationOptions? options)
    {
        options ??= new ConsultationOptions();
        services.AddSingleton(options);
        services.AddSingleton<IChatModel>(_ => CreateModel(options));
        services.AddScoped<ConsultationService>();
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
