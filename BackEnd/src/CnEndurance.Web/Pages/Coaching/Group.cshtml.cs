using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Coaching;

/// <summary>/grupos/{id} — editar/excluir grupo e adicionar/remover atletas (htmx). Grupo de outro treinador → 404.</summary>
[Authorize(Policy = Policies.Coach)]
public class GroupModel(GrupoService grupos, FotoPerfilService fotos, ICurrentUser currentUser) : PageModel
{
    [TempData] public string? StatusMessage { get; set; }
    public Guid Id { get; private set; }
    public string Nome { get; private set; } = "";
    [BindProperty] public GrupoInput Input { get; set; } = new();
    public IReadOnlyList<GrupoMembro> Membros { get; private set; } = [];
    public IReadOnlyList<GrupoMembro> Disponiveis { get; private set; } = [];
    public IReadOnlyDictionary<string, string> Fotos { get; private set; } = new Dictionary<string, string>();
    public string? Mensagem { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        var g = await grupos.ObterAsync(currentUser.Id, id);
        if (g is null) return NotFound();
        Input = new GrupoInput { Nome = g.Nome, Cor = g.Cor ?? "#3B82F6", Descricao = g.Descricao };
        Nome = g.Nome;
        await CarregarMembrosAsync(id);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        var g = await grupos.ObterAsync(currentUser.Id, id);
        if (g is null) return NotFound();
        if (!ModelState.IsValid) { Nome = g.Nome; await CarregarMembrosAsync(id); return Page(); }
        await grupos.EditarAsync(currentUser.Id, id, Input.Nome, Input.Cor, Input.Descricao);
        StatusMessage = "Grupo salvo.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostExcluirAsync(Guid id)
    {
        if (!await grupos.ExcluirAsync(currentUser.Id, id)) return NotFound();
        StatusMessage = "Grupo excluído. Os atletas continuam vinculados a você.";
        return RedirectToPage("/Coaching/Groups");
    }

    public async Task<IActionResult> OnPostAdicionarAsync(Guid id, Guid athleteId)
    {
        var r = await grupos.AdicionarAsync(currentUser.Id, id, athleteId);
        if (r is GrupoService.MembroResultado.GrupoNaoEncontrado or GrupoService.MembroResultado.AtletaSemVinculo) return NotFound();
        return await MembrosAsync(id, "Atleta adicionado ao grupo.");
    }

    public async Task<IActionResult> OnPostRemoverAsync(Guid id, Guid athleteId)
    {
        if (await grupos.ObterAsync(currentUser.Id, id) is null) return NotFound();
        await grupos.RemoverAsync(currentUser.Id, id, athleteId);
        return await MembrosAsync(id, "Atleta removido do grupo.");
    }

    /// <summary>htmx recebe só o bloco de membros; sem htmx, volta para a página.</summary>
    private async Task<IActionResult> MembrosAsync(Guid id, string toast)
    {
        if (Request.Headers["HX-Request"] != "true") return RedirectToPage(new { id });
        await CarregarMembrosAsync(id);
        Response.Toast(toast);
        return Partial("_GrupoMembros", this);
    }

    private async Task CarregarMembrosAsync(Guid id)
    {
        Id = id;
        (Membros, Disponiveis) = await grupos.MembrosAsync(currentUser.Id, id);
        Fotos = await fotos.UrlsAsync(Membros.Concat(Disponiveis).Select(m => m.FotoKey));
    }
}
