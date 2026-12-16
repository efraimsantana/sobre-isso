using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Prescription;

/// <summary>
/// Notificações da prescrição sobre o <see cref="INotificationService"/> (Fase 5). Chamado pelo
/// <see cref="PrescriptionService"/> DEPOIS do SaveChanges, em melhor esforço (falha só vai para o log):
/// <list type="bullet">
/// <item>treinos novos → <b>uma</b> notificação <c>NovoTreino</c> por atleta por operação (não por treino);</item>
/// <item>treino alterado/remarcado ou removido → atleta, só quando o treino é de hoje em diante.</item>
/// <item>treino próprio do atleta (CoachId == AthleteId) → ninguém é notificado.</item>
/// </list>
/// </summary>
public sealed class PrescriptionNotifier(INotificationService notifications, AppDbContext db, ILogger<PrescriptionNotifier> logger) : IPrescriptionNotifier
{
    public static string UrlCalendario(DateOnly data) => $"{AppRoutes.Calendario}?data={Datas.Iso(data)}";

    public async Task TreinosPrescritosAsync(Guid coachId, IReadOnlyList<ScheduledWorkout> treinos, CancellationToken ct = default)
    {
        treinos = treinos.Where(t => !t.CriadoPeloAtleta).ToList();
        if (treinos.Count == 0) return;
        var coach = await NomeAsync(coachId, ct);
        foreach (var doAtleta in treinos.GroupBy(t => t.AthleteId))
        {
            var lista = doAtleta.OrderBy(t => t.Data).ThenBy(t => t.Ordem).ToList();
            var primeiro = lista[0];
            var mensagem = lista.Count == 1
                ? $"{coach} enviou: {primeiro.Nome} ({primeiro.Data:dd/MM}). Bora!"
                : $"{coach} enviou {lista.Count} treinos, a partir de {primeiro.Data:dd/MM}. Bora!";
            await NotificarAsync(doAtleta.Key, NotificationTypes.NovoTreino, lista.Count == 1 ? "Treino novo" : "Treinos novos",
                mensagem, UrlCalendario(primeiro.Data), ct);
        }
    }

    public async Task TreinoAlteradoAsync(Guid coachId, ScheduledWorkout treino, CancellationToken ct = default)
    {
        if (treino.CriadoPeloAtleta || treino.Data < Datas.Hoje()) return;
        var coach = await NomeAsync(coachId, ct);
        await NotificarAsync(treino.AthleteId, NotificationTypes.NovoTreino, "Treino alterado",
            $"{coach} alterou {treino.Nome} ({treino.Data:dd/MM}).", UrlCalendario(treino.Data), ct);
    }

    public async Task TreinosRemovidosAsync(Guid coachId, IReadOnlyList<ScheduledWorkout> treinos, CancellationToken ct = default)
    {
        var hoje = Datas.Hoje();
        var futuros = treinos.Where(t => t.Data >= hoje && !t.CriadoPeloAtleta).ToList();
        if (futuros.Count == 0) return;
        var coach = await NomeAsync(coachId, ct);
        foreach (var doAtleta in futuros.GroupBy(t => t.AthleteId))
        {
            var lista = doAtleta.OrderBy(t => t.Data).ToList();
            var mensagem = lista.Count == 1
                ? $"{coach} removeu {lista[0].Nome} ({lista[0].Data:dd/MM})."
                : $"{coach} removeu {lista.Count} treinos do seu calendário.";
            await NotificarAsync(doAtleta.Key, NotificationTypes.NovoTreino, lista.Count == 1 ? "Treino removido" : "Treinos removidos",
                mensagem, UrlCalendario(lista[0].Data), ct);
        }
    }

    private async Task<string> NomeAsync(Guid userId, CancellationToken ct) =>
        await db.Users.Where(u => u.Id == userId).Select(u => u.Nome).SingleOrDefaultAsync(ct) ?? "Seu treinador";

    private async Task NotificarAsync(Guid userId, string tipo, string titulo, string mensagem, string url, CancellationToken ct)
    {
        try
        {
            await notifications.NotifyAsync(userId, tipo, titulo, mensagem, url, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Falha ao notificar {Tipo} para {UserId}", tipo, userId);
        }
    }
}
