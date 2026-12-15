namespace CnEndurance.Web.Features.Calendar;

/// <summary>Feature Calendar — calendário + endpoints JSON do FullCalendar, tela Hoje.</summary>
public static class CalendarFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddCalendarFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ICalendarService, CalendarService>();
        services.AddScoped<ITodayService, TodayService>();
        return services;
    }
}
