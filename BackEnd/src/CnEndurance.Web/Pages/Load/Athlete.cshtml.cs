using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Load;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Pages.Load;

/// <summary>
/// /atletas/{athleteId}/carga — "Carga do atleta" (treinador com vínculo ativo; demais: 404).
/// Mostra a carga agregada de TODOS os treinadores (§4.7 c) e o histórico de alertas deste treinador.
/// </summary>
[Authorize(Policy = Policies.Coach)]
public class AthleteModel(AppDbContext db, ICoachingAccess access, ILoadService load, ILoadAlertService alertas,
    LoadClock clock, IModalidades modalidades, ICurrentUser me) : PageModel
{
    public Guid AthleteId { get; private set; }
    public string AtletaNome { get; private set; } = "";
    public int Semanas { get; private set; } = 12;
    public LoadFiltrosVm Filtros { get; private set; } = null!;
    public LoadChartsVm Graficos { get; private set; } = null!;
    public LoadAlertsPanelVm Alertas { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(Guid athleteId, int? semanas, Modalidade? modalidade, CancellationToken ct)
    {
        if (!await access.IsActiveCoachOfAsync(me.Id, athleteId, ct)) return NotFound();
        AthleteId = athleteId;
        AtletaNome = await db.Users.Where(u => u.Id == athleteId).Select(u => u.Nome).SingleAsync(ct);
        Semanas = semanas is int s && ProgressModel.Periodos.Contains(s) ? s : 12;
        var dados = await load.WeeklyAsync(athleteId, Semanas, ct);
        var disponiveis = LoadFiltrosVm.ComVolume(modalidades);
        var mod = LoadFiltrosVm.Escolher(modalidade, disponiveis, dados);
        Filtros = new LoadFiltrosVm(Semanas, mod, disponiveis);
        Graficos = new LoadChartsVm(dados, me.Unidade, mod, clock.Hoje());
        Alertas = new LoadAlertsPanelVm(await alertas.HistoryAsync(me.Id, athleteId, 30, ct), MostrarAtleta: false);
        return Page();
    }
}
