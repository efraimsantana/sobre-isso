using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Features.Load;

/// <summary>
/// Recálculo diário dos alertas (aumento brusco e sequência de não realizados — esta depende só da passagem
/// do tempo). Roda uma vez por dia na <see cref="LoadAlertOptions.HoraRecalculo"/> local, para os atletas
/// com vínculo ativo e treinos nas últimas semanas. Desligado no ambiente "Testing".
/// </summary>
public sealed class LoadAlertBackgroundService(
    IServiceScopeFactory scopes,
    IOptions<LoadAlertOptions> options,
    IHostEnvironment env,
    TimeProvider time,
    ILogger<LoadAlertBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.RecalculoDiarioHabilitado || env.IsEnvironment("Testing")) return;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(AteProximaExecucao(), time, stoppingToken);
                await RecalcularTodosAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Falha no recálculo diário de alertas de carga");
                await Task.Delay(TimeSpan.FromMinutes(30), time, stoppingToken);
            }
        }
    }

    private TimeSpan AteProximaExecucao()
    {
        using var scope = scopes.CreateScope();
        var clock = scope.ServiceProvider.GetRequiredService<LoadClock>();
        var hoje = clock.Hoje();
        var alvo = clock.InicioDoDiaUtc(hoje).AddHours(Math.Clamp(options.Value.HoraRecalculo, 0, 23));
        if (alvo <= clock.UtcNow) alvo = clock.InicioDoDiaUtc(hoje.AddDays(1)).AddHours(Math.Clamp(options.Value.HoraRecalculo, 0, 23));
        return alvo - clock.UtcNow;
    }

    public async Task<int> RecalcularTodosAsync(CancellationToken ct)
    {
        List<Guid> atletas;
        using (var scope = scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var desde = scope.ServiceProvider.GetRequiredService<LoadClock>().Hoje().AddDays(-42);
            atletas = await db.CoachingRelationships
                .Where(r => r.Status == CoachingStatus.Active)
                .Select(r => r.AthleteId).Distinct()
                .Where(id => db.ScheduledWorkouts.Any(w => w.AthleteId == id && w.Data >= desde))
                .ToListAsync(ct);
        }

        var total = 0;
        foreach (var athleteId in atletas)
        {
            using var scope = scopes.CreateScope();
            try
            {
                total += (await scope.ServiceProvider.GetRequiredService<ILoadAlertService>().RecalculateAsync(athleteId, ct)).Count;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Falha ao recalcular alertas do atleta {AthleteId}", athleteId);
            }
        }
        logger.LogInformation("Recálculo diário de carga: {Atletas} atletas, {Alertas} alertas novos", atletas.Count, total);
        return total;
    }
}
