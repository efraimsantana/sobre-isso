using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Notifications;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Feedback;

/// <summary>
/// Notificações da feature Feedback sobre o <see cref="INotificationService"/> (Fase 5). Chamado pelos serviços
/// DEPOIS do SaveChanges. Execução → treinador que prescreveu; comentário → a outra parte; avaliação → atleta.
/// </summary>
public sealed class FeedbackNotifier(INotificationService notifications, AppDbContext db, ILogger<FeedbackNotifier> logger) : IFeedbackNotifier
{
    public async Task ExecutionRegisteredAsync(ScheduledWorkout workout, CancellationToken ct = default)
    {
        if (workout.CriadoPeloAtleta) return; // treino próprio: não há treinador a avisar
        var atleta = await NomeAsync(workout.AthleteId, ct);
        var (titulo, msg) = workout.Status == WorkoutStatus.Skipped
            ? ("Treino não realizado", $"{atleta} marcou \"{workout.Nome}\" ({workout.Data:dd/MM}) como não feito.")
            : ("Treino registrado", $"{atleta} registrou \"{workout.Nome}\" ({workout.Data:dd/MM}). Veja como foi.");
        await NotificarAsync(workout.CoachId, NotificationTypes.TreinoRegistrado, titulo, msg, workout.Id, ct);
    }

    public async Task CommentAddedAsync(ScheduledWorkout workout, WorkoutComment comment, CancellationToken ct = default)
    {
        var destinatario = comment.AutorId == workout.AthleteId ? workout.CoachId : workout.AthleteId;
        if (destinatario == comment.AutorId) return;
        var autor = await NomeAsync(comment.AutorId, ct);
        var trecho = comment.Texto.Length > 120 ? comment.Texto[..117] + "…" : comment.Texto;
        await NotificarAsync(destinatario, NotificationTypes.Comentario, $"{autor} comentou em \"{workout.Nome}\"", trecho, workout.Id, ct);
    }

    public async Task ReviewSavedAsync(ScheduledWorkout workout, CoachReview review, CancellationToken ct = default)
    {
        var coach = await NomeAsync(review.CoachId, ct);
        await NotificarAsync(workout.AthleteId, NotificationTypes.Avaliacao, "Treino avaliado",
            $"{coach} deu nota {review.Nota}/5 para \"{workout.Nome}\" ({workout.Data:dd/MM}).", workout.Id, ct);
    }

    private async Task<string> NomeAsync(Guid userId, CancellationToken ct) =>
        await db.Users.Where(u => u.Id == userId).Select(u => u.Nome).SingleOrDefaultAsync(ct) ?? "";

    /// <summary>Melhor esforço: falha de notificação não desfaz nem quebra a operação já salva.</summary>
    private async Task NotificarAsync(Guid userId, string tipo, string titulo, string mensagem, Guid workoutId, CancellationToken ct)
    {
        try
        {
            await notifications.NotifyAsync(userId, tipo, titulo, mensagem, FeedbackRoutes.Detalhe(workoutId), ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Falha ao notificar {Tipo} do treino {WorkoutId}", tipo, workoutId);
        }
    }
}
