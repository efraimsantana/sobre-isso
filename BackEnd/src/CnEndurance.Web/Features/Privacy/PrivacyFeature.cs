namespace CnEndurance.Web.Features.Privacy;

/// <summary>Feature Privacy — exportar / excluir dados (LGPD).</summary>
public static class PrivacyFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddPrivacyFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IPrivacyService, PrivacyService>();
        return services;
    }
}
