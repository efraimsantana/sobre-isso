namespace CnEndurance.Web.Features.Plans;

/// <summary>Feature Plans — planos de N semanas, copiar semana.</summary>
public static class PlansFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddPlansFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IPlansService, PlansService>();
        services.AddScoped<ICopyWeekService, CopyWeekService>();
        return services;
    }
}
