using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Coaching;

/// <summary>/atletas — "Meus atletas": solicitações pendentes e atletas ativos com filtro por grupo.</summary>
[Authorize(Policy = Policies.Coach)]
public class AthletesModel(CoachingQueries queries, GrupoService grupos, VinculoService vinculos, FotoPerfilService fotos, ICurrentUser currentUser) : PageModel
{
    [TempData] public string? StatusMessage { get; set; }
    [BindProperty(SupportsGet = true, Name = "grupo")] public Guid? GrupoId { get; set; }
    public IReadOnlyList<VinculoItem> Pendentes { get; private set; } = [];
    public IReadOnlyList<AtletaItem> Atletas { get; private set; } = [];
    public IReadOnlyList<GrupoResumo> Grupos { get; private set; } = [];
    public IReadOnlyDictionary<string, string> Fotos { get; private set; } = new Dictionary<string, string>();

    public async Task<IActionResult> OnGetAsync()
    {
        Grupos = await grupos.ListarAsync(currentUser.Id);
        if (GrupoId is Guid g && Grupos.All(x => x.Id != g)) return NotFound(); // grupo de outro treinador
        Pendentes = await queries.PendentesDoTreinadorAsync(currentUser.Id);
        Atletas = await queries.AtletasAtivosAsync(currentUser.Id, GrupoId);
        Fotos = await fotos.UrlsAsync(Pendentes.Select(p => p.OutroFotoKey).Concat(Atletas.Select(a => a.FotoKey)));
        return Page();
    }

    public async Task<IActionResult> OnPostAceitarAsync(Guid id) =>
        Resultado(await vinculos.AceitarAsync(currentUser.Id, id), "Solicitação aceita! Novo atleta na equipe.");

    public async Task<IActionResult> OnPostRecusarAsync(Guid id) =>
        Resultado(await vinculos.RecusarAsync(currentUser.Id, id), "Solicitação recusada.");

    private IActionResult Resultado(AcaoResultado r, string ok)
    {
        if (r == AcaoResultado.NaoEncontrado) return NotFound();
        StatusMessage = r == AcaoResultado.Ok ? ok : "Erro: essa solicitação já foi respondida ou cancelada.";
        return RedirectToPage();
    }
}
