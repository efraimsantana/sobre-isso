using System.ComponentModel.DataAnnotations;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Coaching;

/// <summary>/grupos — grupos de atletas do treinador (lista + criar).</summary>
[Authorize(Policy = Policies.Coach)]
public class GroupsModel(GrupoService grupos, ICurrentUser currentUser) : PageModel
{
    [TempData] public string? StatusMessage { get; set; }
    public IReadOnlyList<GrupoResumo> Grupos { get; private set; } = [];
    [BindProperty] public GrupoInput Input { get; set; } = new();

    public async Task OnGetAsync() => Grupos = await grupos.ListarAsync(currentUser.Id);

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) { Grupos = await grupos.ListarAsync(currentUser.Id); return Page(); }
        var g = await grupos.CriarAsync(currentUser.Id, Input.Nome, Input.Cor, Input.Descricao);
        StatusMessage = $"Grupo “{g.Nome}” criado. Agora adicione os atletas.";
        return RedirectToPage("/Coaching/Group", new { id = g.Id });
    }
}

public class GrupoInput
{
    [Required(ErrorMessage = "Dê um nome ao grupo.")]
    [StringLength(GrupoService.NomeMax, ErrorMessage = "Nome muito longo.")]
    [Display(Name = "Nome")]
    public string Nome { get; set; } = "";

    [Display(Name = "Cor")]
    public string? Cor { get; set; } = "#3B82F6";

    [StringLength(GrupoService.DescricaoMax)]
    [Display(Name = "Descrição (opcional)")]
    public string? Descricao { get; set; }
}
