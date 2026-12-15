using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Coaching;

/// <summary>/convite — link e QR code do treinador para compartilhar; regenerar invalida o link antigo.</summary>
[Authorize(Policy = Policies.Coach)]
public class InviteModel(ConviteService convites, ICurrentUser currentUser) : PageModel
{
    [TempData] public string? StatusMessage { get; set; }
    public string Link { get; private set; } = "";
    public string QrSvg { get; private set; } = "";

    public async Task<IActionResult> OnGetAsync()
    {
        var codigo = await convites.CodigoAsync(currentUser.Id);
        if (codigo is null) return NotFound();
        Link = Url.Page("/Coaching/InviteAccept", null, new { codigo }, Request.Scheme)!;
        QrSvg = ConviteService.QrSvg(Link);
        return Page();
    }

    public async Task<IActionResult> OnPostRegenerarAsync()
    {
        if (await convites.RegenerarAsync(currentUser.Id) is null) return NotFound();
        StatusMessage = "Novo link gerado. O link antigo não funciona mais.";
        return RedirectToPage();
    }
}
