using CnEndurance.Web.Domain;

namespace CnEndurance.Web.Features.Prescription;

/// <summary>
/// Ponto de integração com Notifications (Fase 5): chamado DEPOIS de salvar. A implementação padrão não faz nada;
/// a feature Notifications registra a sua com <c>services.AddScoped&lt;IPrescriptionNotifier, ...&gt;()</c>
/// (registrada depois desta, ela prevalece).
/// </summary>
public interface IPrescriptionNotifier
{
    /// <summary>Treinos novos (avulso, envio em massa, cópia de semana, plano). Sugestão: "Treino novo no seu calendário".</summary>
    Task TreinosPrescritosAsync(Guid coachId, IReadOnlyList<ScheduledWorkout> treinos, CancellationToken ct = default);

    /// <summary>Treino customizado ou remarcado.</summary>
    Task TreinoAlteradoAsync(Guid coachId, ScheduledWorkout treino, CancellationToken ct = default);

    /// <summary>Treinos excluídos ou removidos ao desfazer um envio.</summary>
    Task TreinosRemovidosAsync(Guid coachId, IReadOnlyList<ScheduledWorkout> treinos, CancellationToken ct = default);
}

public sealed class NoOpPrescriptionNotifier : IPrescriptionNotifier
{
    public Task TreinosPrescritosAsync(Guid coachId, IReadOnlyList<ScheduledWorkout> treinos, CancellationToken ct = default) => Task.CompletedTask;
    public Task TreinoAlteradoAsync(Guid coachId, ScheduledWorkout treino, CancellationToken ct = default) => Task.CompletedTask;
    public Task TreinosRemovidosAsync(Guid coachId, IReadOnlyList<ScheduledWorkout> treinos, CancellationToken ct = default) => Task.CompletedTask;
}
