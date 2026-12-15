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

/// <summary>
/// /atletas/{athleteId}/copiar-semana?semana=yyyy-MM-dd — copia os treinos DESTE treinador na semana para outra semana,
/// para o mesmo atleta, outros atletas ou grupos. Gera um lote desfazível (/enviar/lote/{id}). Sem vínculo → 404.
/// </summary>
[Authorize(Policy = Policies.Coach)]
public class CopyWeekModel(ICopyWeekService copia, ICoachingAccess access, ICurrentUser currentUser, AppDbContext db) : PageModel
{
    [FromRoute] public Guid AthleteId { get; set; }
    [BindProperty(SupportsGet = true)] public string? Semana { get; set; }
    [BindProperty] public string? Destino { get; set; }
    [BindProperty] public List<Guid> Atletas { get; set; } = [];
    [BindProperty] public List<Guid> Grupos { get; set; } = [];
    [TempData] public string? StatusMessage { get; set; }

    public DateOnly Inicio { get; private set; }
    public string NomeAtleta { get; private set; } = "";
    public IReadOnlyList<ScheduledWorkout> Treinos { get; private set; } = [];
    public DestinatariosVm Destinatarios { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!await CarregarAsync(ct)) return NotFound();
        Destino ??= Datas.Iso(Inicio.AddDays(7));
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!Datas.TryLer(Destino, out var destino))
        {
            ModelState.AddModelError(string.Empty, "Escolha a semana de destino.");
            return await CarregarAsync(ct) ? Page() : NotFound();
        }
        var origem = Datas.TryLer(Semana, out var s) ? s : Datas.Hoje();
        var r = await copia.CopiarAsync(currentUser.Id, new PedidoCopiaSemana(AthleteId, origem, destino, Atletas, Grupos), ct);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        if (!r.Ok)
        {
            foreach (var e in r.Erros) ModelState.AddModelError(string.Empty, e);
            return await CarregarAsync(ct) ? Page() : NotFound();
        }
        StatusMessage = "Semana copiada! Se precisar, dá para desfazer aqui.";
        if (r.Avisos.Count > 0) TempData["Avisos"] = string.Join("\n", r.Avisos.Take(20));
        return Redirect($"/enviar/lote/{r.Valor!.Id}");
    }

    private async Task<bool> CarregarAsync(CancellationToken ct)
    {
        Inicio = PlanDates.InicioDaSemana(Datas.TryLer(Semana, out var s) ? s : Datas.Hoje());
        Semana = Datas.Iso(Inicio);
        var treinos = await copia.TreinosDaSemanaAsync(currentUser.Id, AthleteId, Inicio, ct);
        if (treinos is null) return false;
        Treinos = treinos;
        NomeAtleta = await ConsultasTreinador.NomeAsync(db, AthleteId, ct) ?? "";
        Destinatarios = new DestinatariosVm(
            await ConsultasTreinador.AtletasAtivosAsync(db, access, currentUser.Id, ct),
            await ConsultasTreinador.GruposAsync(db, access, currentUser.Id, ct),
            Atletas, Grupos,
            $"Sem ninguém marcado, a cópia vai para o próprio {NomeAtleta}.");
        return true;
    }
}
