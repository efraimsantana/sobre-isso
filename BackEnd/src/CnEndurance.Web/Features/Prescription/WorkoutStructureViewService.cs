using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Zones;

namespace CnEndurance.Web.Features.Prescription;

/// <summary>
/// Monta a <see cref="EstruturaView"/> de um treino para um atleta, carregando as zonas ATUAIS do atleta e o
/// modelo de zonas do treinador que prescreveu. Use antes de renderizar <c>Pages/Shared/_WorkoutStructure.cshtml</c>.
/// Não checa permissão: chame só depois de autorizar o acesso ao treino (ex.: CanViewWorkoutDetailsAsync).
/// </summary>
public interface IWorkoutStructureViewService
{
    /// <param name="unidade">Unidade de quem está vendo (ICurrentUser.Unidade).</param>
    Task<EstruturaView> ParaTreinoAsync(ScheduledWorkout treino, UnidadeDistancia unidade, CancellationToken ct = default);

    Task<EstruturaView> ParaAtletaAsync(EstruturaTreino estrutura, Guid athleteId, Guid coachId, UnidadeDistancia unidade,
        Modalidade modalidade = Modalidade.Corrida, CancellationToken ct = default);

    /// <summary>Vários treinos de uma vez (listas/calendário): uma consulta de zonas e de modelos.</summary>
    Task<IReadOnlyDictionary<Guid, EstruturaView>> ParaTreinosAsync(IReadOnlyCollection<ScheduledWorkout> treinos, UnidadeDistancia unidade, CancellationToken ct = default);
}

public sealed class WorkoutStructureViewService(IAthleteZonesService zonas) : IWorkoutStructureViewService
{
    public Task<EstruturaView> ParaTreinoAsync(ScheduledWorkout treino, UnidadeDistancia unidade, CancellationToken ct = default) =>
        ParaAtletaAsync(treino.Estrutura, treino.AthleteId, treino.CoachId, unidade, treino.Modalidade, ct);

    public async Task<EstruturaView> ParaAtletaAsync(EstruturaTreino estrutura, Guid athleteId, Guid coachId, UnidadeDistancia unidade,
        Modalidade modalidade = Modalidade.Corrida, CancellationToken ct = default)
    {
        var refs = await zonas.ObterAsync(athleteId, modalidade, ct);
        var modelo = await zonas.ModeloDoTreinadorAsync(coachId, ct);
        return WorkoutStructureRenderer.Montar(estrutura, refs, modelo, unidade, modalidade: modalidade);
    }

    public async Task<IReadOnlyDictionary<Guid, EstruturaView>> ParaTreinosAsync(IReadOnlyCollection<ScheduledWorkout> treinos, UnidadeDistancia unidade, CancellationToken ct = default)
    {
        var resultado = new Dictionary<Guid, EstruturaView>();
        if (treinos.Count == 0) return resultado;
        var modelos = await zonas.ModelosDosTreinadoresAsync(treinos.Select(t => t.CoachId), ct);
        foreach (var grupo in treinos.GroupBy(t => t.Modalidade))
        {
            var refs = await zonas.ObterVariosAsync(grupo.Select(t => t.AthleteId), grupo.Key, ct);
            foreach (var t in grupo)
                resultado[t.Id] = WorkoutStructureRenderer.Montar(t.Estrutura, refs.GetValueOrDefault(t.AthleteId),
                    modelos.GetValueOrDefault(t.CoachId), unidade, modalidade: t.Modalidade);
        }
        return resultado;
    }
}
