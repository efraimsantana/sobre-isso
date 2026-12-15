namespace CnEndurance.Web.Features.Prescription;

/// <summary>Feature Prescription — prescrever / enviar / customizar treinos (AssignmentBatch, desfazer).</summary>
public static class PrescriptionFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddPrescriptionFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IPrescriptionService, PrescriptionService>();
        services.AddScoped<IWorkoutStructureViewService, WorkoutStructureViewService>();
        // Notificações (INotificationService da feature Notifications), chamadas depois do SaveChanges.
        services.AddScoped<IPrescriptionNotifier, PrescriptionNotifier>();
        return services;
    }
}
