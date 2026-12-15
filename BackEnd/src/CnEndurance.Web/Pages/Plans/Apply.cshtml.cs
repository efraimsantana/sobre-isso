using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Plans;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Plans;

/// <summary>/planos/{id}/aplicar — atletas e/ou grupos + data de início. Um PlanAssignment por atleta.</summary>
[Authorize(Policy = Policies.Coach)]
public class ApplyModel(IPlansService planos, ICoachingAccess access, ICurrentUser currentUser, AppDbContext db) : PageModel
{
    [FromRoute] public Guid Id { get; set; }
    [BindProperty(SupportsGet = true)] public List<Guid> Atletas { get; set; } = [];
    [BindProperty] public List<Guid> Grupos { get; set; } = [];
    [BindProperty] public string? DataInicio { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public TrainingPlan Plano { get; private set; } = null!;
    public DestinatariosVm Destinatarios { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!await CarregarAsync(ct)) return NotFound();
        DataInicio ??= Datas.Iso(PlanDates.InicioDaSemana(Datas.Hoje()).AddDays(7));
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!Datas.TryLer(DataInicio, out var inicio))
        {
            ModelState.AddModelError(string.Empty, "Escolha a data de início.");
            return await CarregarAsync(ct) ? Page() : NotFound();
        }
        var r = await planos.AplicarAsync(currentUser.Id, Id, Atletas, Grupos, inicio, ct);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        if (!r.Ok)
        {
            foreach (var e in r.Erros) ModelState.AddModelError(string.Empty, e);
            return await CarregarAsync(ct) ? Page() : NotFound();
        }
        var v = r.Valor!;
        StatusMessage = $"Plano aplicado: {v.Treinos} treino(s) para {v.Atletas} atleta(s)."
            + (v.Pulados > 0 ? $" {v.Pulados} treino(s) da primeira semana ficaram de fora por serem antes do início." : "");
        if (r.Avisos.Count > 0) TempData["Avisos"] = string.Join("\n", r.Avisos.Take(20));
        return Redirect($"/planos/{Id}");
    }

    private async Task<bool> CarregarAsync(CancellationToken ct)
    {
        var p = await planos.ObterAsync(currentUser.Id, Id, ct);
        if (p is null) return false;
        Plano = p;
        Destinatarios = new DestinatariosVm(
            await ConsultasTreinador.AtletasAtivosAsync(db, access, currentUser.Id, ct),
            await ConsultasTreinador.GruposAsync(db, access, currentUser.Id, ct),
            Atletas, Grupos);
        return true;
    }
}
