using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CnEndurance.Web.Features.Feedback;

/// <summary>Feature Feedback — execução, fotos, comentários, avaliação do treinador.</summary>
public static class FeedbackFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddFeedbackFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ExecutionService>();
        services.AddScoped<PhotoService>();
        services.AddScoped<WorkoutFeedbackService>();
        services.AddScoped<RegisterListService>();
        // Ponto de integração: Notifications substitui por uma implementação real (ver IFeedbackNotifier).
        services.TryAddScoped<IFeedbackNotifier, NoOpFeedbackNotifier>();
        return services;
    }
}
