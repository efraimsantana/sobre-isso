namespace CnEndurance.Web.Features.Coaching;

/// <summary>Feature Coaching — vínculo atleta ↔ treinador, convites (link/QR), grupos.</summary>
public static class CoachingFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddCoachingFeature(this IServiceCollection services, IConfiguration configuration)
    {
        return services;
    }
}
