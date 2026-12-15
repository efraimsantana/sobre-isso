using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Coaching;

/// <summary>/treinadores/buscar — busca por nome ou especialidade (só quem aceita alunos e tem e-mail confirmado).</summary>
[Authorize(Policy = Policies.Athlete)]
public class SearchModel(CoachingQueries queries, FotoPerfilService fotos, ICurrentUser currentUser) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")] public string? Termo { get; set; }
    public IReadOnlyList<TreinadorResumo> Resultados { get; private set; } = [];
    public IReadOnlyDictionary<string, string> Fotos { get; private set; } = new Dictionary<string, string>();

    public async Task OnGetAsync()
    {
        Resultados = await queries.BuscarTreinadoresAsync(Termo, currentUser.Id);
        Fotos = await fotos.UrlsAsync(Resultados.Select(r => r.FotoKey));
    }
}
