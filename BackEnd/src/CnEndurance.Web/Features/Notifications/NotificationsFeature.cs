using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CnEndurance.Web.Features.Notifications;

/// <summary>Feature Notifications — notificações in-app e Web Push.</summary>
public static class NotificationsFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddNotificationsFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<NotificationsOptions>(configuration.GetSection(NotificationsOptions.Section));
        services.AddHttpClient<IPushSender, WebPushSender>(c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<TrainingReminderJob>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddHostedService<TrainingReminderService>();
        return services;
    }
}
