using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Features.Notifications;

/// <summary>Lembrete do treino de amanhã: um aviso por atleta com os treinos <see cref="WorkoutStatus.Planned"/> da data.</summary>
public sealed class TrainingReminderJob(AppDbContext db, INotificationService notifications)
{
    public static string UrlDoDia(DateOnly data) => $"/calendario?data={data:yyyy-MM-dd}";

    /// <summary>Envia os lembretes de <paramref name="data"/>. Idempotente: não repete para quem já recebeu. Retorna quantos foram enviados.</summary>
    public async Task<int> RunAsync(DateOnly data, CancellationToken ct = default)
    {
        var treinos = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.Data == data && w.Status == WorkoutStatus.Planned && w.Tipo != TipoTreino.Descanso)
            .OrderBy(w => w.AthleteId).ThenBy(w => w.Ordem)
            // Treino próprio (CoachId == AthleteId): sem "com {treinador}".
            .Select(w => new { w.AthleteId, w.Nome, Treinador = w.CoachId == w.AthleteId ? null : w.Coach.Nome })
            .ToListAsync(ct);
        if (treinos.Count == 0) return 0;

        var url = UrlDoDia(data);
        var atletas = treinos.Select(t => t.AthleteId).Distinct().ToList();
        var jaAvisados = await db.Notifications.AsNoTracking()
            .Where(n => atletas.Contains(n.UserId) && n.Tipo == NotificationTypes.LembreteTreino && n.Url == url)
            .Select(n => n.UserId)
            .ToListAsync(ct);

        var enviados = 0;
        foreach (var grupo in treinos.Where(t => !jaAvisados.Contains(t.AthleteId)).GroupBy(t => t.AthleteId))
        {
            var lista = grupo.ToList();
            var mensagem = lista.Count == 1
                ? (lista[0].Treinador is null ? $"{lista[0].Nome}. Bora!" : $"{lista[0].Nome} com {lista[0].Treinador}. Bora!")
                : $"{lista.Count} treinos: {string.Join(" e ", lista.Select(t => t.Nome))}. Bora!";
            await notifications.NotifyAsync(grupo.Key, NotificationTypes.LembreteTreino, "Treino amanhã", mensagem, url, ct);
            enviados++;
        }
        return enviados;
    }
}

/// <summary>Dispara <see cref="TrainingReminderJob"/> uma vez por dia na hora configurada (Notifications:Lembrete).</summary>
public sealed class TrainingReminderService(IServiceScopeFactory scopes, IOptions<NotificationsOptions> options, TimeProvider clock,
    ILogger<TrainingReminderService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opt = options.Value.Lembrete;
        if (!opt.Habilitado) return;
        var fuso = ResolverFuso(opt.FusoHorario);

        while (!stoppingToken.IsCancellationRequested)
        {
            var agoraUtc = clock.GetUtcNow();
            var proxima = ProximaExecucao(agoraUtc, opt.Hora, fuso);
            try
            {
                await Task.Delay(proxima - agoraUtc, clock, stoppingToken);
            }
            catch (OperationCanceledException) { return; }

            try
            {
                var hojeLocal = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), fuso).DateTime);
                using var scope = scopes.CreateScope();
                var job = scope.ServiceProvider.GetRequiredService<TrainingReminderJob>();
                var enviados = await job.RunAsync(hojeLocal.AddDays(1), stoppingToken);
                logger.LogInformation("Lembretes do treino de amanhã enviados: {Quantidade}", enviados);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Falha no job de lembrete de treino");
            }
        }
    }

    /// <summary>Próximo instante (UTC) em que o relógio local marca <paramref name="hora"/>:00.</summary>
    public static DateTimeOffset ProximaExecucao(DateTimeOffset agoraUtc, int hora, TimeZoneInfo fuso)
    {
        var local = TimeZoneInfo.ConvertTime(agoraUtc, fuso);
        var alvo = new DateTime(local.Year, local.Month, local.Day, Math.Clamp(hora, 0, 23), 0, 0, DateTimeKind.Unspecified);
        if (alvo <= local.DateTime) alvo = alvo.AddDays(1);
        return new DateTimeOffset(alvo, fuso.GetUtcOffset(alvo)).ToUniversalTime();
    }

    public static TimeZoneInfo ResolverFuso(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
    }
}
