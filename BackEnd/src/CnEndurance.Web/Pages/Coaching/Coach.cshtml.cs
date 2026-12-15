using System.ComponentModel.DataAnnotations;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Pages.Coaching;

/// <summary>/treinadores/{id} — perfil público do treinador + solicitação de vínculo (atleta).</summary>
public class CoachModel(CoachingQueries queries, VinculoService vinculos, FotoPerfilService fotos, AppDbContext db, ICurrentUser currentUser) : PageModel
{
    [TempData] public string? StatusMessage { get; set; }
    public TreinadorResumo Treinador { get; private set; } = null!;
    public string? FotoUrl { get; private set; }
    public CoachingStatus? StatusAtual { get; private set; }
    public bool PodeSolicitar { get; private set; }
    [BindProperty] public SolicitacaoInput Solicitacao { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(Guid id) => await CarregarAsync(id) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (!await CarregarAsync(id)) return NotFound();
        if (!ModelState.IsValid) return Page();
        var r = await vinculos.SolicitarAsync(currentUser.Id, id, Solicitacao.Foco, Solicitacao.Mensagem, CoachingOrigem.Busca);
        StatusMessage = r.Mensagem;
        return r.Ok ? RedirectToPage("/Coaching/Coaches") : RedirectToPage(new { id });
    }

    private async Task<bool> CarregarAsync(Guid id)
    {
        var t = await queries.TreinadorVisivelAsync(id, currentUser.Id);
        if (t is null) return false;
        Treinador = t;
        FotoUrl = await fotos.UrlAsync(t.FotoKey);
        StatusAtual = await db.CoachingRelationships.AsNoTracking()
            .Where(r => r.CoachId == id && r.AthleteId == currentUser.Id && (r.Status == CoachingStatus.Pending || r.Status == CoachingStatus.Active))
            .Select(r => (CoachingStatus?)r.Status).FirstOrDefaultAsync();
        PodeSolicitar = currentUser.IsAthlete && id != currentUser.Id && StatusAtual is null && t.AceitandoAlunos;
        return true;
    }
}

public class SolicitacaoInput
{
    [StringLength(VinculoRegras.FocoMax)]
    [Display(Name = "Foco (opcional)")]
    public string? Foco { get; set; }

    [StringLength(VinculoRegras.MensagemMax)]
    [Display(Name = "Mensagem (opcional)")]
    public string? Mensagem { get; set; }
}
