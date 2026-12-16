using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Feedback;

public sealed record CommentView(Guid Id, string AutorNome, string Texto, DateTime CriadoEm, bool DoTreinador, bool Meu);

public sealed class WorkoutFeedbackDetail
{
    public required ScheduledWorkout Workout { get; init; }
    public required string AtletaNome { get; init; }
    public required string TreinadorNome { get; init; }
    public required string TreinadorCor { get; init; }
    public WorkoutExecution? Execution => Workout.Execution;
    public CoachReview? Review => Workout.Review;
    public required IReadOnlyList<PhotoView> Fotos { get; init; }
    public required IReadOnlyList<CommentView> Comentarios { get; init; }
    public bool SouAtleta { get; init; }
    public bool PodeComentar { get; init; }
    public bool PodeAvaliar { get; init; }
}

/// <summary>
/// Detalhe do treino executado, conversa (WorkoutComment) e avaliação (CoachReview). Visível só para o atleta
/// dono e o treinador que prescreveu (§4.7 d, §5) — demais recebem nulo/NotFound.
/// </summary>
public sealed class WorkoutFeedbackService(
    AppDbContext db,
    ICoachingAccess access,
    PhotoService photos,
    IFeedbackNotifier notifier,
    TimeProvider time)
{
    public const int MaxComentario = 2000;

    public async Task<WorkoutFeedbackDetail?> LoadAsync(Guid userId, Guid workoutId, CancellationToken ct = default)
    {
        var workout = await db.ScheduledWorkouts.AsNoTracking()
            .Include(w => w.Execution).Include(w => w.Review)
            .Include(w => w.Athlete).Include(w => w.Coach).ThenInclude(c => c.CoachProfile)
            .SingleOrDefaultAsync(w => w.Id == workoutId, ct);
        if (workout is null || !await access.CanViewWorkoutDetailsAsync(userId, workout, ct)) return null;

        return new WorkoutFeedbackDetail
        {
            Workout = workout,
            AtletaNome = workout.Athlete.Nome,
            TreinadorNome = workout.CriadoPeloAtleta ? FeedbackUi.TreinoProprio : workout.Coach.Nome,
            TreinadorCor = (workout.CriadoPeloAtleta ? null : workout.Coach.CoachProfile?.CorNoCalendario) ?? "#FD5602",
            Fotos = await photos.ListAsync(userId, workout, ct) ?? [],
            Comentarios = await CommentsAsync(userId, workout, ct),
            SouAtleta = userId == workout.AthleteId,
            PodeComentar = await access.CanCommentAsync(userId, workout, ct),
            PodeAvaliar = await access.CanReviewAsync(userId, workout, ct),
        };
    }

    public async Task<IReadOnlyList<CommentView>> CommentsAsync(Guid userId, ScheduledWorkout workout, CancellationToken ct = default) =>
        await db.WorkoutComments.AsNoTracking()
            .Where(c => c.ScheduledWorkoutId == workout.Id)
            .OrderBy(c => c.CriadoEm)
            .Select(c => new CommentView(c.Id, c.Autor.Nome, c.Texto, c.CriadoEm, c.AutorId == workout.CoachId && !workout.CriadoPeloAtleta, c.AutorId == userId))
            .ToListAsync(ct);

    /// <summary>Workout (sem tracking) se o usuário pode ver os detalhes; senão nulo.</summary>
    public async Task<ScheduledWorkout?> FindForDetailsAsync(Guid userId, Guid workoutId, CancellationToken ct = default)
    {
        var w = await db.ScheduledWorkouts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == workoutId, ct);
        return w is not null && await access.CanViewWorkoutDetailsAsync(userId, w, ct) ? w : null;
    }

    public async Task<FeedbackResult> AddCommentAsync(Guid userId, Guid workoutId, string? texto, CancellationToken ct = default)
    {
        var workout = await db.ScheduledWorkouts.AsNoTracking().SingleOrDefaultAsync(w => w.Id == workoutId, ct);
        if (workout is null || !await access.CanCommentAsync(userId, workout, ct)) return FeedbackResult.NaoEncontrado;
        texto = texto?.Trim();
        if (string.IsNullOrEmpty(texto)) return FeedbackResult.Invalido("Texto", "Escreva alguma coisa.");
        if (texto.Length > MaxComentario) return FeedbackResult.Invalido("Texto", $"No máximo {MaxComentario} caracteres.");

        var comment = new WorkoutComment { ScheduledWorkoutId = workoutId, AutorId = userId, Texto = texto, CriadoEm = time.GetUtcNow().UtcDateTime };
        db.WorkoutComments.Add(comment);
        await db.SaveChangesAsync(ct);
        await notifier.CommentAddedAsync(workout, comment, ct);
        return FeedbackResult.Sucesso;
    }

    /// <summary>Avaliação do treinador que prescreveu, só depois da execução registrada. Regrava se já existir.</summary>
    public async Task<FeedbackResult> SaveReviewAsync(Guid userId, Guid workoutId, int? nota, string? comentario, CancellationToken ct = default)
    {
        var workout = await db.ScheduledWorkouts.Include(w => w.Review).SingleOrDefaultAsync(w => w.Id == workoutId, ct);
        if (workout is null || !await access.CanViewWorkoutDetailsAsync(userId, workout, ct)) return FeedbackResult.NaoEncontrado;
        if (!await access.CanReviewAsync(userId, workout, ct))
            return userId == workout.CoachId && !workout.CriadoPeloAtleta
                ? FeedbackResult.Invalido("", "A avaliação abre depois que o atleta registrar o treino.")
                : FeedbackResult.NaoEncontrado;
        if (nota is not (>= 1 and <= 5)) return FeedbackResult.Invalido("Nota", "Dê uma nota de 1 a 5.");
        comentario = string.IsNullOrWhiteSpace(comentario) ? null : comentario.Trim();
        if (comentario?.Length > MaxComentario) return FeedbackResult.Invalido("Comentario", $"No máximo {MaxComentario} caracteres.");

        var review = workout.Review ?? new CoachReview { ScheduledWorkoutId = workout.Id };
        if (workout.Review is null) db.CoachReviews.Add(review);
        review.CoachId = userId;
        review.Nota = nota.Value;
        review.ComentarioAvaliacao = comentario;
        review.CriadoEm = time.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        await notifier.ReviewSavedAsync(workout, review, ct);
        return FeedbackResult.Sucesso;
    }
}
