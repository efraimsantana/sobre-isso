using CnEndurance.Web.Features.Calendar;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Features.Load;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Calendar;

/// <summary>
/// /hoje — modo atleta: treino(s) do dia com alvos convertidos, próximos treinos e contagem para a próxima prova.
/// Modo treinador: painel (§6) — solicitações pendentes, alertas de carga, treinos aguardando avaliação, atletas sem
/// treino na próxima semana e provas próximas.
/// </summary>
public class TodayModel(
    ITodayService hoje,
    CoachingQueries coaching,
    ILoadAlertService alertas,
    ICurrentUser currentUser) : PageModel
{
    public bool ModoTreinador { get; private set; }
    public HojeAtleta? Atleta { get; private set; }
    public PainelTreinador? Painel { get; private set; }
    public IReadOnlyList<VinculoItem> Pendentes { get; private set; } = [];
    public IReadOnlyList<LoadAlertView> Alertas { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var me = currentUser.Id;
        var dia = Datas.Hoje();
        if (currentUser.Modo == ModoUso.Treinador)
        {
            ModoTreinador = true;
            Pendentes = await coaching.PendentesDoTreinadorAsync(me, ct);
            Alertas = await alertas.OpenForCoachAsync(me, 5, ct);
            Painel = await hoje.PainelAsync(me, dia, ct);
        }
        else
        {
            Atleta = await hoje.HojeDoAtletaAsync(me, dia, currentUser.Unidade, ct);
        }
        return Page();
    }
}
