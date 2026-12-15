namespace CnEndurance.Web.Features.Goals;

/// <summary>Feature Goals — provas e objetivos.</summary>
public static class GoalsFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddGoalsFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IGoalsService, GoalsService>();
        return services;
    }
}
