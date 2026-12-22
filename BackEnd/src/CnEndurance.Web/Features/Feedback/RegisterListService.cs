using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Load;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Feedback;

public sealed record RegisterListItem(Guid Id, DateOnly Data, string Nome, TipoTreino Tipo, Modalidade Modalidade, WorkoutStatus Status,
    string TreinadorNome, string TreinadorCor, int? DistanciaRealM, int? DuracaoRealSeg, int Fotos, bool TemAvaliacao,
    int? PaceMedioSegKm, Dictionary<string, decimal>? Metricas);

/// <summary>Treinos do atleta para a tela /registrar: pendentes (até hoje, sem registro) e registrados recentemente.</summary>
public sealed class RegisterListService(AppDbContext db, LoadClock clock)
{
    public const int DiasPendentes = 14;
    public const int DiasRecentes = 21;

    public async Task<(IReadOnlyList<RegisterListItem> Pendentes, IReadOnlyList<RegisterListItem> Recentes)> ListAsync(Guid athleteId, CancellationToken ct = default)
    {
        var hoje = clock.Hoje();
        var inicio = hoje.AddDays(-Math.Max(DiasPendentes, DiasRecentes));
        var itens = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.AthleteId == athleteId && w.Data <= hoje && w.Data >= inicio && w.Tipo != TipoTreino.Descanso)
            .OrderByDescending(w => w.Data).ThenBy(w => w.Ordem)
            .Select(w => new RegisterListItem(w.Id, w.Data, w.Nome, w.Tipo, w.Modalidade, w.Status,
                w.CoachId == w.AthleteId ? FeedbackUi.TreinoProprio : w.Coach.Nome,
                w.CoachId != w.AthleteId && w.Coach.CoachProfile != null ? w.Coach.CoachProfile.CorNoCalendario : "#FD5602",
                w.Execution != null ? w.Execution.DistanciaRealM : null,
                w.Execution != null ? w.Execution.DuracaoRealSeg : null,
                w.Photos.Count, w.Review != null,
                w.Execution != null ? w.Execution.PaceMedioSegKm : null,
                w.Execution != null ? w.Execution.MetricasEspecificas : null))
            .ToListAsync(ct);
        var pendentes = itens.Where(i => i.Status == WorkoutStatus.Planned && i.Data >= hoje.AddDays(-DiasPendentes)).ToList();
        var recentes = itens.Where(i => i.Status != WorkoutStatus.Planned && i.Data >= hoje.AddDays(-DiasRecentes)).ToList();
        return (pendentes, recentes);
    }
}
