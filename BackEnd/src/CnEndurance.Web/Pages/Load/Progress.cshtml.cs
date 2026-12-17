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
    /// <summary>Volume é por distância: fortalecimento fica de fora do seletor (entra só em sessões, tempo e sRPE).</summary>
    public IReadOnlyList<Modalidade> Modalidades => modalidades.Habilitadas.Where(ModalidadeInfo.TemDistancia).ToList();
    public WeeklyLoad SemanaAtual => Graficos.Semanas[^1];

    public async Task OnGetAsync(int? semanas, Modalidade? modalidade, CancellationToken ct)
    {
        Semanas = semanas is int s && Periodos.Contains(s) ? s : 12;
        var mod = modalidade is Modalidade m && Modalidades.Contains(m) ? m : Modalidades.FirstOrDefault();
        var dados = await load.WeeklyAsync(me.Id, Semanas, ct);
        Graficos = new LoadChartsVm(dados, me.Unidade, mod, clock.Hoje());
    }
}
