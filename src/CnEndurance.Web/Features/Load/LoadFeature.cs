using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CnEndurance.Web.Features.Load;

/// <summary>Feature Load — carga de treino (sRPE) e alertas.</summary>
public static class LoadFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddLoadFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LoadOptions>(configuration.GetSection(LoadOptions.Section));
        services.Configure<LoadAlertOptions>(configuration.GetSection(LoadAlertOptions.Section));
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<LoadClock>();
        services.AddScoped<ILoadService, LoadService>();
        services.AddScoped<ILoadAlertService, LoadAlertService>();
        // Ponto de integração: Notifications substitui por uma implementação real (ver ILoadAlertNotifier).
        services.TryAddScoped<ILoadAlertNotifier, NoOpLoadAlertNotifier>();
        services.AddSingleton<LoadAlertBackgroundService>();
        services.AddHostedService(sp => sp.GetRequiredService<LoadAlertBackgroundService>());
        return services;
    }
}
