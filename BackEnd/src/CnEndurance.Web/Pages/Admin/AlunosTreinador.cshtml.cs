using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Admin;

/// <summary>
/// /admin/treinadores/{id}/alunos — quem são os atletas de um treinador (ativos, pedidos pendentes e ex-alunos).
/// Só Admin (404 para os demais e para id que não é treinador). Só cadastro e vínculo: sem treinos nem saúde.
/// </summary>
public class AlunosTreinadorModel(SolicitacaoTreinadorService solicitacoes, FotoPerfilService fotos, ICurrentUser currentUser) : PageModel
{
    public AlunosDoTreinador Dados { get; private set; } = null!;
    public IReadOnlyDictionary<string, string> Fotos { get; private set; } = new Dictionary<string, string>();

    public string? Foto(string? key) => key is not null && Fotos.TryGetValue(key, out var u) ? u : null;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (!currentUser.IsAdmin) return NotFound();
        var dados = await solicitacoes.AlunosAsync(id, ct);
        if (dados is null) return NotFound();
        Dados = dados;
        Fotos = await fotos.UrlsAsync(
            dados.Ativos.Concat(dados.Pendentes).Concat(dados.Encerrados).Select(a => a.FotoPerfilKey).Append(dados.FotoPerfilKey), ct);
        return Page();
    }

    public static string NomeOrigem(CoachingOrigem o) => o == CoachingOrigem.Convite ? "Convite" : "Busca";
}
