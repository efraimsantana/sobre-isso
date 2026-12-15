using CnEndurance.Web.Data;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Goals;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Goals;

/// <summary>
/// /provas/editar/{id?} — cria (<c>?atleta=</c>; sem atleta = o próprio usuário) ou edita prova/objetivo.
/// Atleta e qualquer treinador com vínculo ativo (§5). Sem permissão → 404.
/// </summary>
public class EditModel(IGoalsService goals, ICoachingAccess access, ICurrentUser currentUser, AppDbContext db) : PageModel
{
    [FromRoute] public Guid? Id { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? Atleta { get; set; }
    [BindProperty] public GoalForm Input { get; set; } = new();
    [TempData] public string? StatusMessage { get; set; }

    public Guid AthleteId { get; private set; }
    public string NomeAtleta { get; private set; } = "";
    public bool Proprio => AthleteId == currentUser.Id;
    public bool Novo => Id is null;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (Id is Guid id)
        {
            var g = await goals.ObterAsync(currentUser.Id, id, ct);
            if (g is null) return NotFound();
            AthleteId = g.AthleteId;
            Input = GoalForm.De(g, currentUser.Unidade);
        }
        else
        {
            AthleteId = Atleta ?? currentUser.Id;
            if (!await access.CanManageGoalsAsync(currentUser.Id, AthleteId, ct)) return NotFound();
            if (Datas.TryLer(Request.Query["data"], out var d)) Input.Data = Datas.Iso(d);
        }
        await CarregarNomeAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        Resultado<CnEndurance.Web.Domain.AthleteGoal> r;
        if (Id is Guid id) r = await goals.AtualizarAsync(currentUser.Id, id, Input, currentUser.Unidade, ct);
        else r = await goals.CriarAsync(currentUser.Id, Atleta ?? currentUser.Id, Input, currentUser.Unidade, ct);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        if (!r.Ok)
        {
            foreach (var e in r.Erros) ModelState.AddModelError(string.Empty, e);
            AthleteId = Id is Guid ? (await goals.ObterAsync(currentUser.Id, Id.Value, ct))!.AthleteId : Atleta ?? currentUser.Id;
            await CarregarNomeAsync(ct);
            return Page();
        }
        StatusMessage = Novo ? "Prova salva! Ela já aparece no calendário." : "Alterações salvas.";
        return Voltar(r.Valor!.AthleteId);
    }

    public async Task<IActionResult> OnPostExcluirAsync(CancellationToken ct)
    {
        if (Id is not Guid id) return NotFound();
        var g = await goals.ObterAsync(currentUser.Id, id, ct);
        if (g is null) return NotFound();
        var athleteId = g.AthleteId;
        var r = await goals.ExcluirAsync(currentUser.Id, id, ct);
        if (!r.Ok) return NotFound();
        StatusMessage = "Prova excluída.";
        return Voltar(athleteId);
    }

    private IActionResult Voltar(Guid athleteId) =>
        athleteId == currentUser.Id ? Redirect("/provas") : Redirect($"/provas?atleta={athleteId}");

    private async Task CarregarNomeAsync(CancellationToken ct) =>
        NomeAtleta = await ConsultasTreinador.NomeAsync(db, AthleteId, ct) ?? "";
}
