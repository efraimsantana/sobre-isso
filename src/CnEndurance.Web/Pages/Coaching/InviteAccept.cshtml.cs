using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Coaching;

/// <summary>
/// /convite/{codigo} — pública (PublicPages). Sem login: mostra o treinador e leva ao cadastro/login com
/// returnUrl para cá; ao voltar logado, o atleta confirma a solicitação (Origem = Convite).
/// Código inexistente → 404.
/// </summary>
public class InviteAcceptModel(CoachingQueries queries, VinculoService vinculos, FotoPerfilService fotos, ICurrentUser currentUser) : PageModel
{
    [TempData] public string? StatusMessage { get; set; }
    public TreinadorResumo Treinador { get; private set; } = null!;
    public string? FotoUrl { get; private set; }
    public string Codigo { get; private set; } = "";
    public string ReturnUrl => $"/convite/{Codigo}";
    [BindProperty] public SolicitacaoInput Solicitacao { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(string codigo) => await CarregarAsync(codigo) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync(string codigo)
    {
        if (!await CarregarAsync(codigo)) return NotFound();
        if (!currentUser.IsAuthenticated) return RedirectToPage("/Account/Login", new { returnUrl = ReturnUrl });
        if (!ModelState.IsValid) return Page();

        var r = await vinculos.SolicitarAsync(currentUser.Id, Treinador.Id, Solicitacao.Foco, Solicitacao.Mensagem, CoachingOrigem.Convite);
        StatusMessage = r.Mensagem;
        return r.Ok ? RedirectToPage("/Coaching/Coaches") : RedirectToPage(new { codigo = Codigo });
    }

    private async Task<bool> CarregarAsync(string codigo)
    {
        var t = await queries.TreinadorPorConviteAsync(codigo);
        if (t is null) return false;
        Treinador = t;
        Codigo = codigo.Trim().ToUpperInvariant();
        // Foto do treinador também para visitante: a URL é pré-assinada e curta; é a foto pública do convite.
        FotoUrl = await fotos.UrlAsync(t.FotoKey);
        return true;
    }
}
