namespace CnEndurance.Web.Features.Catalog;

/// <summary>Feature Catalog — catálogo de treinos do treinador.</summary>
public static class CatalogFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddCatalogFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ICatalogService, CatalogService>();
        return services;
    }
}
