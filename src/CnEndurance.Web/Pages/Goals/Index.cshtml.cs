using CnEndurance.Web.Data;
using CnEndurance.Web.Features.Goals;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Goals;

/// <summary>
/// /provas — provas e objetivos. Atleta: as suas. Treinador: <c>?atleta={id}</c> (vínculo ativo, senão 404);
/// sem atleta no modo treinador mostra a lista de atletas para escolher.
/// </summary>
public class IndexModel(IGoalsService goals, ICoachingAccess access, ICurrentUser currentUser, AppDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? Atleta { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public Guid? AthleteId { get; private set; }
    public bool Proprio { get; private set; }
    public string NomeAtleta { get; private set; } = "";
    public IReadOnlyList<GoalItem> Itens { get; private set; } = [];
    public IReadOnlyList<ConsultasTreinador.AtletaOpcao> Atletas { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var me = currentUser.Id;
        if (Atleta is Guid a && a != me)
        {
            var lista = await goals.ListarAsync(me, a, ct);
            if (lista is null) return NotFound();
            AthleteId = a;
            Itens = lista;
            NomeAtleta = await ConsultasTreinador.NomeAsync(db, a, ct) ?? "";
            return Page();
        }
        if (currentUser.Modo == ModoUso.Treinador)
        {
            Atletas = await ConsultasTreinador.AtletasAtivosAsync(db, access, me, ct);
            return Page();
        }
        AthleteId = me;
        Proprio = true;
        Itens = await goals.ListarAsync(me, me, ct) ?? [];
        return Page();
    }
}
