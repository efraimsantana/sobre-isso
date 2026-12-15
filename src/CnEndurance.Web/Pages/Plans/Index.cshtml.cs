using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Plans;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Plans;

/// <summary>/planos — planos de N semanas do treinador (só os dele).</summary>
[Authorize(Policy = Policies.Coach)]
public class IndexModel(IPlansService planos, ICurrentUser currentUser) : PageModel
{
    [BindProperty(SupportsGet = true)] public bool Arquivados { get; set; }
    [BindProperty] public PlanoForm Input { get; set; } = new();
    [TempData] public string? StatusMessage { get; set; }

    public IReadOnlyList<PlanoResumo> Planos { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct) =>
        Planos = await planos.ListarAsync(currentUser.Id, Arquivados, ct);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var r = await planos.CriarAsync(currentUser.Id, Input, ct);
        if (!r.Ok)
        {
            foreach (var e in r.Erros) ModelState.AddModelError(string.Empty, e);
            Planos = await planos.ListarAsync(currentUser.Id, Arquivados, ct);
            return Page();
        }
        StatusMessage = "Plano criado! Agora monte as semanas.";
        return Redirect($"/planos/{r.Valor!.Id}");
    }
}
