using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Infrastructure.Auth;

/// <summary>
/// Regras centrais de acesso (PLANO.md §5). Toda checagem de permissão passa por aqui —
/// diretamente ou via IAuthorizationService (handlers em ResourceAuthorizationHandlers.cs).
/// Ao encerrar um vínculo o treinador perde TODO o acesso, inclusive aos treinos que prescreveu.
/// </summary>
public interface ICoachingAccess
{
    /// <summary>Existe vínculo Active entre treinador e atleta.</summary>
    Task<bool> IsActiveCoachOfAsync(Guid coachId, Guid athleteId, CancellationToken ct = default);

    /// <summary>Consulta com os ids dos atletas com vínculo Active do treinador (para filtrar listas).</summary>
    IQueryable<Guid> ActiveAthleteIds(Guid coachId);

    /// <summary>Ver calendário, provas, zonas e carga de um atleta: o próprio atleta ou treinador ativo.</summary>
    Task<bool> CanViewAthleteDataAsync(Guid userId, Guid athleteId, CancellationToken ct = default);

    /// <summary>Editar zonas / cadastrar provas e objetivos: o atleta ou treinador ativo.</summary>
    Task<bool> CanEditAthleteZonesAsync(Guid userId, Guid athleteId, CancellationToken ct = default);
    Task<bool> CanManageGoalsAsync(Guid userId, Guid athleteId, CancellationToken ct = default);

    /// <summary>Criar treinos PARA um atleta: somente treinador com vínculo ativo.</summary>
    Task<bool> CanCreateWorkoutForAsync(Guid coachId, Guid athleteId, CancellationToken ct = default);

    /// <summary>Cadastrar treino próprio (CoachId == AthleteId): o atleta, só no próprio calendário.</summary>
    bool CanCreateOwnWorkout(Guid userId, Guid athleteId);

    /// <summary>Ver o resumo do treino (tipo, duração/distância, status): atleta dono ou qualquer treinador ativo.</summary>
    Task<bool> CanViewWorkoutSummaryAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default);

    /// <summary>Ver detalhes (execução, fotos, conversa, avaliação): atleta dono e o treinador que prescreveu (com vínculo ativo).</summary>
    Task<bool> CanViewWorkoutDetailsAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default);

    /// <summary>
    /// Editar / excluir / remarcar / duplicar: quem criou. Treino do treinador → só ele (com vínculo ativo);
    /// o atleta NUNCA mexe em treino enviado pelo treinador. Treino próprio do atleta → só o atleta.
    /// </summary>
    Task<bool> CanEditWorkoutAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default);

    /// <summary>Registrar execução e enviar fotos: somente o atleta dono.</summary>
    bool CanRegisterExecution(Guid userId, ScheduledWorkout workout);

    /// <summary>Comentar: atleta dono e treinador que prescreveu.</summary>
    Task<bool> CanCommentAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default);

    /// <summary>Avaliar (nota): treinador que prescreveu, após execução registrada. Treino próprio do atleta não tem avaliação.</summary>
    Task<bool> CanReviewAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default);

    /// <summary>Catálogo, planos, grupos: somente o treinador dono.</summary>
    bool CanManageCoachResource(Guid userId, ICoachOwned resource);
}

public sealed class CoachingAccess(AppDbContext db) : ICoachingAccess
{
    public Task<bool> IsActiveCoachOfAsync(Guid coachId, Guid athleteId, CancellationToken ct = default) =>
        coachId == athleteId
            ? Task.FromResult(false)
            : db.CoachingRelationships.AnyAsync(r => r.CoachId == coachId && r.AthleteId == athleteId && r.Status == CoachingStatus.Active, ct);

    public IQueryable<Guid> ActiveAthleteIds(Guid coachId) =>
        db.CoachingRelationships.Where(r => r.CoachId == coachId && r.Status == CoachingStatus.Active).Select(r => r.AthleteId);

    public async Task<bool> CanViewAthleteDataAsync(Guid userId, Guid athleteId, CancellationToken ct = default) =>
        userId == athleteId || await IsActiveCoachOfAsync(userId, athleteId, ct);

    public Task<bool> CanEditAthleteZonesAsync(Guid userId, Guid athleteId, CancellationToken ct = default) =>
        CanViewAthleteDataAsync(userId, athleteId, ct);

    public Task<bool> CanManageGoalsAsync(Guid userId, Guid athleteId, CancellationToken ct = default) =>
        CanViewAthleteDataAsync(userId, athleteId, ct);

    public Task<bool> CanCreateWorkoutForAsync(Guid coachId, Guid athleteId, CancellationToken ct = default) =>
        IsActiveCoachOfAsync(coachId, athleteId, ct);

    public Task<bool> CanViewWorkoutSummaryAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default) =>
        CanViewAthleteDataAsync(userId, workout.AthleteId, ct);

    public async Task<bool> CanViewWorkoutDetailsAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default) =>
        userId == workout.AthleteId
        || (userId == workout.CoachId && await IsActiveCoachOfAsync(userId, workout.AthleteId, ct));

    public bool CanCreateOwnWorkout(Guid userId, Guid athleteId) => userId == athleteId;

    public async Task<bool> CanEditWorkoutAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default) =>
        workout.CriadoPeloAtleta
            ? userId == workout.AthleteId
            : userId == workout.CoachId && await IsActiveCoachOfAsync(userId, workout.AthleteId, ct);

    public bool CanRegisterExecution(Guid userId, ScheduledWorkout workout) => userId == workout.AthleteId;

    public Task<bool> CanCommentAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default) =>
        CanViewWorkoutDetailsAsync(userId, workout, ct);

    public async Task<bool> CanReviewAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default)
    {
        if (workout.CriadoPeloAtleta || !await CanEditWorkoutAsync(userId, workout, ct)) return false;
        return workout.Execution is not null
            || await db.WorkoutExecutions.AnyAsync(e => e.ScheduledWorkoutId == workout.Id, ct);
    }

    public bool CanManageCoachResource(Guid userId, ICoachOwned resource) => resource.CoachId == userId;
}
