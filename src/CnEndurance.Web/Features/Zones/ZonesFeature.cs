namespace CnEndurance.Web.Features.Zones;

/// <summary>Feature Zones — zonas do atleta / modelo do treinador (usa Domain/Zones/ZoneResolver).</summary>
public static class ZonesFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddZonesFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAthleteZonesService, AthleteZonesService>();
        return services;
    }
}
