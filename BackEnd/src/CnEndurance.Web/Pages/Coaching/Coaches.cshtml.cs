using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Coaching;

/// <summary>/treinadores — "Meus treinadores" do atleta: ativos, solicitações e histórico.</summary>
[Authorize(Policy = Policies.Athlete)]
public class CoachesModel(CoachingQueries queries, VinculoService vinculos, FotoPerfilService fotos, ICurrentUser currentUser) : PageModel
{
    [TempData] public string? StatusMessage { get; set; }
    public IReadOnlyList<VinculoItem> Ativos { get; private set; } = [];
    public IReadOnlyList<VinculoItem> Pendentes { get; private set; } = [];
    public IReadOnlyList<VinculoItem> Historico { get; private set; } = [];
    public IReadOnlyDictionary<string, string> Fotos { get; private set; } = new Dictionary<string, string>();

    public async Task OnGetAsync()
    {
        var todos = await queries.VinculosDoAtletaAsync(currentUser.Id);
        Ativos = todos.Where(v => v.Status == CoachingStatus.Active).OrderBy(v => v.OutroNome).ToList();
        Pendentes = todos.Where(v => v.Status == CoachingStatus.Pending).ToList();
        Historico = todos.Where(v => !VinculoRegras.EstaAberto(v.Status)).ToList();
        Fotos = await fotos.UrlsAsync(todos.Select(v => v.OutroFotoKey));
    }

    public async Task<IActionResult> OnPostCancelarAsync(Guid id) =>
        Resultado(await vinculos.CancelarAsync(currentUser.Id, id), "Solicitação cancelada.");

    public async Task<IActionResult> OnPostEncerrarAsync(Guid id) =>
        Resultado(await vinculos.EncerrarAsync(currentUser.Id, id), "Vínculo encerrado. Seu histórico de treinos continua com você.");

    private IActionResult Resultado(AcaoResultado r, string ok)
    {
        if (r == AcaoResultado.NaoEncontrado) return NotFound();
        StatusMessage = r == AcaoResultado.Ok ? ok : "Erro: essa ação não vale mais para este vínculo.";
        return RedirectToPage();
    }
}
