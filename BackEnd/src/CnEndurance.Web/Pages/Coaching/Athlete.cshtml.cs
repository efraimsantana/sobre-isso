using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Coaching;

/// <summary>/atletas/{id} — ficha básica do atleta. Só treinador com vínculo ativo; senão 404 (§5).</summary>
[Authorize(Policy = Policies.Coach)]
public class AthleteModel(CoachingQueries queries, GrupoService grupos, VinculoService vinculos, FotoPerfilService fotos, ICurrentUser currentUser) : PageModel
{
    [TempData] public string? StatusMessage { get; set; }
    public FichaAtleta Ficha { get; private set; } = null!;
    public string? FotoUrl { get; private set; }
    public IReadOnlyList<(GrupoTag Grupo, bool Membro)> Grupos { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var ficha = await queries.FichaAsync(currentUser.Id, id);
        if (ficha is null) return NotFound();
        Ficha = ficha;
        FotoUrl = await fotos.UrlAsync(ficha.Atleta.FotoPerfilKey);
        Grupos = await grupos.GruposDoAtletaAsync(currentUser.Id, id);
        return Page();
    }

    public async Task<IActionResult> OnPostGrupoAsync(Guid id, Guid grupoId, bool membro)
    {
        if (membro)
        {
            var r = await grupos.AdicionarAsync(currentUser.Id, grupoId, id);
            if (r is GrupoService.MembroResultado.GrupoNaoEncontrado or GrupoService.MembroResultado.AtletaSemVinculo) return NotFound();
        }
        else if (!await grupos.RemoverAsync(currentUser.Id, grupoId, id)
                 && await grupos.ObterAsync(currentUser.Id, grupoId) is null)
        {
            return NotFound();
        }
        StatusMessage = "Grupos atualizados.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostEncerrarAsync(Guid id, Guid vinculoId)
    {
        var ficha = await queries.FichaAsync(currentUser.Id, id);
        if (ficha is null || ficha.Vinculo.Id != vinculoId) return NotFound();
        var r = await vinculos.EncerrarAsync(currentUser.Id, vinculoId);
        if (r == AcaoResultado.NaoEncontrado) return NotFound();
        StatusMessage = "Vínculo encerrado.";
        return RedirectToPage("/Coaching/Athletes");
    }
}
