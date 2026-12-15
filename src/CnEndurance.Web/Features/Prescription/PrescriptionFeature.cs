using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CnEndurance.Web.Features.Prescription;

/// <summary>Feature Prescription — prescrever / enviar / customizar treinos (AssignmentBatch, desfazer).</summary>
public static class PrescriptionFeature
{
    /// <summary>Registra os serviços da feature. Já é chamado em Program.cs — preencha aqui, não mexa em Program.cs.</summary>
    public static IServiceCollection AddPrescriptionFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IPrescriptionService, PrescriptionService>();
        services.AddScoped<IWorkoutStructureViewService, WorkoutStructureViewService>();
        // Notifications (Fase 5) substitui registrando a própria implementação com AddScoped.
        services.TryAddScoped<IPrescriptionNotifier, NoOpPrescriptionNotifier>();
        return services;
    }
}
