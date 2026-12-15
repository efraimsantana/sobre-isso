using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Feedback;

/// <summary>/registrar — treinos pendentes e registrados recentemente do atleta logado.</summary>
[Authorize(Policy = Policies.Athlete)]
public class RegisterModel(RegisterListService lista, ICurrentUser me) : PageModel
{
    public IReadOnlyList<RegisterListItem> Pendentes { get; private set; } = [];
    public IReadOnlyList<RegisterListItem> Recentes { get; private set; } = [];

    [TempData] public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        (Pendentes, Recentes) = await lista.ListAsync(me.Id, ct);
    }
}
