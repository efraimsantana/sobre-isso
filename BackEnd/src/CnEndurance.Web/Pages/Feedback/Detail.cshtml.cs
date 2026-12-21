using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Feedback;

/// <summary>
/// /treinos/{id}/execucao — execução, fotos, conversa e avaliação. Só o atleta dono e o treinador que
/// prescreveu (com vínculo ativo); qualquer outro usuário recebe 404.
/// </summary>
public class DetailModel(WorkoutFeedbackService feedback, PhotoService fotos, ICurrentUser me) : PageModel
{
    public WorkoutFeedbackDetail Detalhe { get; private set; } = null!;
    [TempData] public string? StatusMessage { get; set; }
    public string? ErroAvaliacao { get; private set; }

    public sealed record ConversaVm(Guid WorkoutId, IReadOnlyList<CommentView> Comentarios, bool PodeComentar, string? Erro = null);

    public ConversaVm Conversa => new(Detalhe.Workout.Id, Detalhe.Comentarios, Detalhe.PodeComentar);

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        var d = await feedback.LoadAsync(me.Id, id, ct);
        if (d is null) return NotFound();
        Detalhe = d;
        return Page();
    }

    /// <summary>Novo comentário. Com htmx devolve só a conversa (_FeedbackConversation).</summary>
    public async Task<IActionResult> OnPostComentarAsync(Guid id, string? texto, CancellationToken ct)
    {
        var r = await feedback.AddCommentAsync(me.Id, id, texto, ct);
        if (r.NotFound) return NotFound();
        if (Request.Headers.ContainsKey("HX-Request"))
        {
            var w = await feedback.FindForDetailsAsync(me.Id, id, ct);
            if (w is null) return NotFound();
            var lista = await feedback.CommentsAsync(me.Id, w, ct);
            if (r.Ok) Response.Toast("Comentário enviado.");
            return Partial("_FeedbackConversation", new ConversaVm(id, lista, true, r.Ok ? null : r.Erros.Values.FirstOrDefault()));
        }
        if (!r.Ok) StatusMessage = "Erro: " + r.Erros.Values.FirstOrDefault();
        return Redirect(FeedbackRoutes.Detalhe(id) + "#conversa");
    }

    public async Task<IActionResult> OnPostAvaliarAsync(Guid id, int? nota, string? comentario, CancellationToken ct)
    {
        var r = await feedback.SaveReviewAsync(me.Id, id, nota, comentario, ct);
        if (r.NotFound) return NotFound();
        StatusMessage = r.Ok ? "Avaliação salva. O atleta vai ver." : "Erro: " + r.Erros.Values.FirstOrDefault();
        return Redirect(FeedbackRoutes.Detalhe(id) + "#avaliacao");
    }

    public async Task<IActionResult> OnPostExcluirFotoAsync(Guid id, Guid fotoId, CancellationToken ct)
    {
        if (!await fotos.DeleteAsync(me.Id, fotoId, ct)) return NotFound();
        StatusMessage = "Foto excluída.";
        return Redirect(FeedbackRoutes.Detalhe(id) + "#fotos");
    }
}
