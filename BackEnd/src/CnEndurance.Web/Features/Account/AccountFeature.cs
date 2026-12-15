using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CnEndurance.Web.Features.Account;

/// <summary>Feature Account — cadastro, login, perfis, consentimento LGPD.</summary>
public static class AccountFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddAccountFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<FotoPerfilService>();
        services.AddScoped<PerfilService>();
        services.AddScoped<ISolicitacaoTreinadorNotifier, SolicitacaoTreinadorNotifier>();
        services.AddScoped<SolicitacaoTreinadorService>();
        services.Configure<AdminOptions>(configuration.GetSection(AdminOptions.Section));
        services.AddScoped<AdminBootstrapper>();
        services.AddHostedService<AdminBootstrapHostedService>();
        services.AddScoped<DevSeeder>();
        services.AddHostedService<DevSeedHostedService>(); // só age em Development
        return services;
    }
}
