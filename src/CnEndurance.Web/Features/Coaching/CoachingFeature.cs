using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CnEndurance.Web.Features.Coaching;

/// <summary>Feature Coaching — vínculo atleta ↔ treinador, convites (link/QR), grupos.</summary>
public static class CoachingFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddCoachingFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<VinculoService>();
        services.AddScoped<CoachingQueries>();
        services.AddScoped<GrupoService>();
        services.AddScoped<ConviteService>();
        // Fase 5: substituir/estender com notificação in-app/push (ver ICoachingNotifier).
        services.AddScoped<ICoachingNotifier, CoachingNotifier>();
        return services;
    }
}
