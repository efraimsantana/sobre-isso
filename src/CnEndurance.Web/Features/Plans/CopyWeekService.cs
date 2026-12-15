using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Plans;

/// <summary>
/// Copiar semana: os treinos que ESTE treinador prescreveu para o atleta na semana de origem vão para a semana de
/// destino — do mesmo atleta, de outros atletas e/ou de grupos. Sem destinatários = o próprio atleta.
/// </summary>
public sealed record PedidoCopiaSemana(
    Guid AthleteIdOrigem,
    DateOnly SemanaOrigem,
    DateOnly SemanaDestino,
    IReadOnlyList<Guid> AtletaIds,
    IReadOnlyList<Guid> GrupoIds);

public interface ICopyWeekService
{
    /// <summary>Treinos do treinador para o atleta na semana (segunda a domingo de <paramref name="semana"/>). Null = sem vínculo ativo.</summary>
    Task<IReadOnlyList<ScheduledWorkout>?> TreinosDaSemanaAsync(Guid coachId, Guid athleteId, DateOnly semana, CancellationToken ct = default);

    /// <summary>
    /// Copia via <see cref="IPrescriptionService.PrescreverAsync"/> com <c>OrigemLote(CopiaSemana)</c> — gera um
    /// AssignmentBatch desfazível em /enviar/lote/{id} e uma notificação NovoTreino por atleta.
    /// </summary>
    Task<Resultado<AssignmentBatch>> CopiarAsync(Guid coachId, PedidoCopiaSemana pedido, CancellationToken ct = default);
}

public sealed class CopyWeekService(AppDbContext db, ICoachingAccess access, IPrescriptionService prescricao) : ICopyWeekService
{
    public async Task<IReadOnlyList<ScheduledWorkout>?> TreinosDaSemanaAsync(Guid coachId, Guid athleteId, DateOnly semana, CancellationToken ct = default)
    {
        if (!await access.IsActiveCoachOfAsync(coachId, athleteId, ct)) return null;
        var inicio = PlanDates.InicioDaSemana(semana);
        var fim = inicio.AddDays(6);
        return await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.AthleteId == athleteId && w.CoachId == coachId && w.Data >= inicio && w.Data <= fim)
            .OrderBy(w => w.Data).ThenBy(w => w.Ordem)
            .ToListAsync(ct);
    }

    public async Task<Resultado<AssignmentBatch>> CopiarAsync(Guid coachId, PedidoCopiaSemana pedido, CancellationToken ct = default)
    {
        var treinos = await TreinosDaSemanaAsync(coachId, pedido.AthleteIdOrigem, pedido.SemanaOrigem, ct);
        if (treinos is null) return Resultado<AssignmentBatch>.NaoEncontrado();

        var destinos = await prescricao.ExpandirDestinatariosAsync(coachId, pedido.AtletaIds, pedido.GrupoIds, ct);
        if (destinos is null) return Resultado<AssignmentBatch>.NaoEncontrado();
        var atletasDiretos = pedido.AtletaIds.Distinct().ToList();
        if (destinos.Count == 0)
        {
            if (pedido.GrupoIds.Count > 0) return Resultado<AssignmentBatch>.Invalido("Os grupos escolhidos não têm atletas ativos.");
            destinos = [pedido.AthleteIdOrigem];
            atletasDiretos = [pedido.AthleteIdOrigem];
        }

        var erros = Validar(treinos.Count, pedido.SemanaOrigem, pedido.SemanaDestino, destinos.Contains(pedido.AthleteIdOrigem));
        if (erros.Count > 0) return Resultado<AssignmentBatch>.Invalido(erros);

        var rascunhos = (from a in destinos
                         from w in treinos
                         select new RascunhoTreino(a, PlanDates.DataNaSemanaDestino(w.Data, pedido.SemanaOrigem, pedido.SemanaDestino),
                             ConteudoTreino.De(w), w.TemplateId, w.NotaDoTreinador)).ToList();
        var lote = new OrigemLote(AssignmentBatchOrigem.CopiaSemana,
            new DestinatariosEnvio { AtletaIds = atletasDiretos, GrupoIds = pedido.GrupoIds.Distinct().ToList() });

        var r = await prescricao.PrescreverAsync(coachId, rascunhos, lote, ct);
        if (!r.Ok) return new(r.Status, null, r.Erros, r.Avisos);
        var loteId = r.Valor![0].AssignmentBatchId!.Value;
        var batch = await db.AssignmentBatches.AsNoTracking().SingleAsync(b => b.Id == loteId, ct);
        return Resultado<AssignmentBatch>.Sucesso(batch, r.Avisos);
    }

    /// <summary>Regras do pedido (puro): precisa ter treinos e não pode copiar a semana sobre ela mesma para o mesmo atleta.</summary>
    public static List<string> Validar(int treinosNaOrigem, DateOnly semanaOrigem, DateOnly semanaDestino, bool incluiOrigem)
    {
        var erros = new List<string>();
        if (treinosNaOrigem == 0) erros.Add("Você não tem treinos nesta semana para copiar.");
        if (incluiOrigem && PlanDates.InicioDaSemana(semanaOrigem) == PlanDates.InicioDaSemana(semanaDestino))
            erros.Add("Para o mesmo atleta, escolha outra semana de destino.");
        return erros;
    }
}
