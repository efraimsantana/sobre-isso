using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Load;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Load;

/// <summary>/progresso — "Meu progresso": volume e carga semanais (planejado × realizado) do atleta logado.</summary>
[Authorize(Policy = Policies.Athlete)]
public class ProgressModel(ILoadService load, LoadClock clock, IModalidades modalidades, ICurrentUser me) : PageModel
{
    public static readonly int[] Periodos = [8, 12, 26];

    public int Semanas { get; private set; } = 12;
    public LoadChartsVm Graficos { get; private set; } = null!;
    public LoadFiltrosVm Filtros { get; private set; } = null!;
    public WeeklyLoad SemanaAtual => Graficos.Semanas[^1];

    public async Task OnGetAsync(int? semanas, Modalidade? modalidade, CancellationToken ct)
    {
        Semanas = semanas is int s && Periodos.Contains(s) ? s : 12;
        var dados = await load.WeeklyAsync(me.Id, Semanas, ct);
        var disponiveis = LoadFiltrosVm.ComVolume(modalidades);
        var mod = LoadFiltrosVm.Escolher(modalidade, disponiveis, dados);
        Filtros = new LoadFiltrosVm(Semanas, mod, disponiveis);
        Graficos = new LoadChartsVm(dados, me.Unidade, mod, clock.Hoje());
    }
}
