using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Features.Load;

/// <summary>
/// PONTO DE INTEGRAÇÃO com Notifications (Fase 5): chamado depois que cada <see cref="LoadAlert"/> é gravado
/// (um por treinador ativo). A implementação padrão não faz nada; a feature Notifications deve registrar a sua
/// (services.Replace / AddScoped depois de AddLoadFeature) criando Notification + Web Push para alert.CoachId,
/// com Url = <see cref="LoadRoutes.CargaDoAtleta"/>(alert.AthleteId).
/// </summary>
public interface ILoadAlertNotifier
{
    Task AlertCreatedAsync(LoadAlert alert, CancellationToken ct = default);
}

public sealed class NoOpLoadAlertNotifier : ILoadAlertNotifier
{
    public Task AlertCreatedAsync(LoadAlert alert, CancellationToken ct = default) => Task.CompletedTask;
}

public sealed record LoadAlertView(Guid Id, Guid AthleteId, string AthleteNome, LoadAlertTipo Tipo, string Detalhe, DateTime CriadoEm, DateTime? ResolvidoEm)
{
    public string Titulo => LoadAlertRules.Titulo(Tipo);
    public string Icone => LoadAlertRules.Icone(Tipo);
}

/// <summary>Alertas de carga e saúde (§4.7 c). Exposto para o painel do treinador.</summary>
public interface ILoadAlertService
{
    /// <summary>Recalcula aumento brusco e sequência de não realizados para o atleta; grava alertas novos para todos os treinadores ativos.</summary>
    Task<IReadOnlyList<LoadAlert>> RecalculateAsync(Guid athleteId, CancellationToken ct = default);

    /// <summary>Chamado ao registrar/alterar uma execução: dor relatada (imediato) + recálculo.</summary>
    Task<IReadOnlyList<LoadAlert>> OnExecutionRegisteredAsync(Guid scheduledWorkoutId, CancellationToken ct = default);

    /// <summary>Alertas em aberto do treinador (só atletas com vínculo ativo), mais recentes primeiro.</summary>
    Task<IReadOnlyList<LoadAlertView>> OpenForCoachAsync(Guid coachId, int max = 50, CancellationToken ct = default);
    Task<int> CountOpenForCoachAsync(Guid coachId, CancellationToken ct = default);

    /// <summary>Histórico de alertas de um atleta para o treinador (vazio se não houver vínculo ativo).</summary>
    Task<IReadOnlyList<LoadAlertView>> HistoryAsync(Guid coachId, Guid athleteId, int max = 50, CancellationToken ct = default);

    /// <summary>Marca o alerta como resolvido. Falso se não for do treinador ou o vínculo não estiver ativo.</summary>
    Task<bool> ResolveAsync(Guid coachId, Guid alertId, CancellationToken ct = default);
}

public sealed class LoadAlertService(
    AppDbContext db,
    ILoadService load,
    ICoachingAccess access,
    ILoadAlertNotifier notifier,
    LoadClock clock,
    IOptions<LoadAlertOptions> options) : ILoadAlertService
{
    private readonly LoadAlertOptions _opt = options.Value;

    public async Task<IReadOnlyList<LoadAlert>> RecalculateAsync(Guid athleteId, CancellationToken ct = default)
    {
        var hoje = clock.Hoje();
        var semanaAtual = LoadCalculator.InicioSemana(hoje);
        var primeira = semanaAtual.AddDays(-7 * Math.Max(_opt.SemanasBase, 1));
        // Para a sequência de não realizados olhamos um pouco mais para trás.
        var inicioBusca = primeira.AddDays(-28);
        var treinos = await load.WorkoutsAsync(athleteId, inicioBusca, semanaAtual.AddDays(6), ct);

        var semanas = LoadCalculator.Semanas(treinos.Where(t => t.Data >= primeira), primeira, semanaAtual);
        var candidatos = new List<AlertCandidate>();
        candidatos.AddRange(LoadAlertRules.AumentoBrusco(semanas[^1], semanas.Take(semanas.Count - 1).ToList(), _opt));
        if (LoadAlertRules.SequenciaNaoRealizados(treinos, hoje, _opt) is { } seq) candidatos.Add(seq);

        return await GravarAsync(athleteId, candidatos, ct);
    }

    public async Task<IReadOnlyList<LoadAlert>> OnExecutionRegisteredAsync(Guid scheduledWorkoutId, CancellationToken ct = default)
    {
        var w = await db.ScheduledWorkouts.AsNoTracking()
            .Where(x => x.Id == scheduledWorkoutId)
            .Select(x => new { x.AthleteId, x.Nome, x.Data, Exec = x.Execution })
            .SingleOrDefaultAsync(ct);
        if (w is null) return [];

        var criados = new List<LoadAlert>();
        if (w.Exec is { TeveDor: true } e)
            criados.AddRange(await GravarAsync(w.AthleteId, [LoadAlertRules.DorRelatada(w.Nome, w.Data, e.DorLocal, e.DorIntensidade)], ct));
        criados.AddRange(await RecalculateAsync(w.AthleteId, ct));
        return criados;
    }

    private async Task<IReadOnlyList<LoadAlert>> GravarAsync(Guid athleteId, IReadOnlyList<AlertCandidate> candidatos, CancellationToken ct)
    {
        if (candidatos.Count == 0) return [];
        var coachIds = await db.CoachingRelationships
            .Where(r => r.AthleteId == athleteId && r.Status == CoachingStatus.Active && r.CoachId != athleteId)
            .Select(r => r.CoachId).Distinct().ToListAsync(ct);
        if (coachIds.Count == 0) return [];

        var novos = new List<LoadAlert>();
        foreach (var c in candidatos)
        {
            var desde = clock.InicioDoDiaUtc(c.Referencia);
            var idx = c.Detalhe.IndexOf(" da semana", StringComparison.Ordinal);
            var prefixoVolume = idx > 0 ? c.Detalhe[..idx] : c.Detalhe;
            var existentes = db.LoadAlerts.Where(a => a.AthleteId == athleteId && a.Tipo == c.Tipo);
            // Deduplicação: dor → mesmo texto (mesmo treino); demais → mesmo tipo desde a referência
            // (semana do aumento ou início da sequência). Volume: também por modalidade (texto).
            existentes = c.Tipo switch
            {
                LoadAlertTipo.DorRelatada => existentes.Where(a => a.Detalhe == c.Detalhe),
                LoadAlertTipo.AumentoBruscoVolume => existentes.Where(a => a.CriadoEm >= desde && a.Detalhe.StartsWith(prefixoVolume)),
                _ => existentes.Where(a => a.CriadoEm >= desde),
            };
            var jaAlertados = await existentes.Select(a => a.CoachId).Distinct().ToListAsync(ct);
            foreach (var coachId in coachIds.Except(jaAlertados))
            {
                var alert = new LoadAlert { AthleteId = athleteId, CoachId = coachId, Tipo = c.Tipo, Detalhe = c.Detalhe, CriadoEm = clock.UtcNow };
                db.LoadAlerts.Add(alert);
                novos.Add(alert);
            }
        }
        if (novos.Count == 0) return [];
        await db.SaveChangesAsync(ct);
        foreach (var a in novos) await notifier.AlertCreatedAsync(a, ct);
        return novos;
    }

    public async Task<IReadOnlyList<LoadAlertView>> OpenForCoachAsync(Guid coachId, int max = 50, CancellationToken ct = default) =>
        await Project(db.LoadAlerts.Where(a => a.CoachId == coachId && a.ResolvidoEm == null
                                               && access.ActiveAthleteIds(coachId).Contains(a.AthleteId)))
            .Take(max).ToListAsync(ct);

    public Task<int> CountOpenForCoachAsync(Guid coachId, CancellationToken ct = default) =>
        db.LoadAlerts.CountAsync(a => a.CoachId == coachId && a.ResolvidoEm == null
                                      && access.ActiveAthleteIds(coachId).Contains(a.AthleteId), ct);

    public async Task<IReadOnlyList<LoadAlertView>> HistoryAsync(Guid coachId, Guid athleteId, int max = 50, CancellationToken ct = default)
    {
        if (!await access.IsActiveCoachOfAsync(coachId, athleteId, ct)) return [];
        return await Project(db.LoadAlerts.Where(a => a.CoachId == coachId && a.AthleteId == athleteId)).Take(max).ToListAsync(ct);
    }

    public async Task<bool> ResolveAsync(Guid coachId, Guid alertId, CancellationToken ct = default)
    {
        var alert = await db.LoadAlerts.SingleOrDefaultAsync(a => a.Id == alertId && a.CoachId == coachId, ct);
        if (alert is null || !await access.IsActiveCoachOfAsync(coachId, alert.AthleteId, ct)) return false;
        alert.ResolvidoEm ??= clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private IQueryable<LoadAlertView> Project(IQueryable<LoadAlert> q) =>
        from a in q
        join u in db.Users on a.AthleteId equals u.Id
        orderby a.CriadoEm descending
        select new LoadAlertView(a.Id, a.AthleteId, u.Nome, a.Tipo, a.Detalhe, a.CriadoEm, a.ResolvidoEm);
}
