using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Features.Load;

public sealed class LoadOptions
{
    public const string Section = "Load";
    /// <summary>Fuso usado para "hoje" e para o início das semanas (IANA).</summary>
    public string FusoHorario { get; set; } = "America/Sao_Paulo";
}

/// <summary>"Hoje" no fuso da aplicação (as datas dos treinos são DateOnly locais).</summary>
public sealed class LoadClock(TimeProvider time, IOptions<LoadOptions> options)
{
    private readonly TimeZoneInfo _tz = FindTz(options.Value.FusoHorario);

    public DateOnly Hoje() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), _tz).DateTime);
    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    /// <summary>Instante UTC do início (00:00 local) da data.</summary>
    public DateTime InicioDoDiaUtc(DateOnly data) =>
        TimeZoneInfo.ConvertTimeToUtc(data.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), _tz);

    private static TimeZoneInfo FindTz(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
    }
}

/// <summary>
/// Carga do atleta (§4.7 c). Calculada sobre TODOS os treinos do atleta, de todos os treinadores.
/// Não checa permissão: a página chama <c>ICoachingAccess.CanViewAthleteDataAsync</c> antes.
/// </summary>
public interface ILoadService
{
    Task<IReadOnlyList<LoadWorkout>> WorkoutsAsync(Guid athleteId, DateOnly de, DateOnly ate, CancellationToken ct = default);
    /// <summary>Últimas <paramref name="semanas"/> semanas até a semana atual (inclusive), da mais antiga para a mais nova.</summary>
    Task<IReadOnlyList<WeeklyLoad>> WeeklyAsync(Guid athleteId, int semanas, CancellationToken ct = default);
}

public sealed class LoadService(AppDbContext db, LoadClock clock) : ILoadService
{
    public async Task<IReadOnlyList<LoadWorkout>> WorkoutsAsync(Guid athleteId, DateOnly de, DateOnly ate, CancellationToken ct = default)
    {
        var rows = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.AthleteId == athleteId && w.Data >= de && w.Data <= ate && w.Tipo != TipoTreino.Descanso)
            .OrderBy(w => w.Data).ThenBy(w => w.Ordem)
            .Select(w => new
            {
                w.Id, w.Data, w.Modalidade, w.Status, w.Estrutura,
                Dist = w.Execution != null ? w.Execution.DistanciaRealM : null,
                Dur = w.Execution != null ? w.Execution.DuracaoRealSeg : null,
                Carga = w.Execution != null ? w.Execution.CargaSrpe : 0,
            })
            .ToListAsync(ct);
        return rows.Select(r =>
        {
            var (distPlan, durPlan) = LoadCalculator.EstimarPlanejado(r.Estrutura);
            // Volume em tempo (ciclismo): passo por distância também vale tempo, com a mesma estimativa exibida no treino.
            if (ModalidadeInfo.Volume(r.Modalidade) == TipoVolume.Tempo)
                durPlan = WorkoutEstimator.Estimar(r.Estrutura, modalidade: r.Modalidade).DuracaoSeg;
            return new LoadWorkout(r.Id, r.Data, r.Modalidade, r.Status, distPlan, durPlan, r.Dist, r.Dur, r.Carga);
        }).ToList();
    }

    public async Task<IReadOnlyList<WeeklyLoad>> WeeklyAsync(Guid athleteId, int semanas, CancellationToken ct = default)
    {
        var atual = LoadCalculator.InicioSemana(clock.Hoje());
        var primeira = atual.AddDays(-7 * (Math.Max(1, semanas) - 1));
        var treinos = await WorkoutsAsync(athleteId, primeira, atual.AddDays(6), ct);
        return LoadCalculator.Semanas(treinos, primeira, atual);
    }
}
