using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Notifications;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Load;

/// <summary>
/// Notifica os treinadores sobre alertas de carga/dor (Fase 5). <see cref="LoadAlertService"/> chama depois do
/// SaveChanges, agrupando: um <c>NotifyManyAsync</c> por (atleta, tipo, detalhe) para todos os treinadores alertados.
/// </summary>
public sealed class LoadAlertNotifier(INotificationService notifications, AppDbContext db, ILogger<LoadAlertNotifier> logger) : ILoadAlertNotifier
{
    public Task AlertCreatedAsync(LoadAlert alert, CancellationToken ct = default) => AlertsCreatedAsync([alert], ct);

    public async Task AlertsCreatedAsync(IReadOnlyCollection<LoadAlert> alerts, CancellationToken ct = default)
    {
        foreach (var grupo in alerts.GroupBy(a => (a.AthleteId, a.Tipo, a.Detalhe)))
        {
            try
            {
                var atleta = await db.Users.Where(u => u.Id == grupo.Key.AthleteId).Select(u => u.Nome).SingleOrDefaultAsync(ct) ?? "";
                await notifications.NotifyManyAsync(grupo.Select(a => a.CoachId).Distinct(), NotificationTypes.AlertaCarga,
                    $"{LoadAlertRules.Titulo(grupo.Key.Tipo)}: {atleta}", grupo.Key.Detalhe,
                    LoadRoutes.CargaDoAtleta(grupo.Key.AthleteId), ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning(e, "Falha ao notificar alerta {Tipo} do atleta {AthleteId}", grupo.Key.Tipo, grupo.Key.AthleteId);
            }
        }
    }
}
