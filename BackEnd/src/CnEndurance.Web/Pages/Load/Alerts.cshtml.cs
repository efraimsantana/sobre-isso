using CnEndurance.Web.Features.Load;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Load;

/// <summary>/alertas — alertas de carga/dor em aberto do treinador (só atletas com vínculo ativo).</summary>
[Authorize(Policy = Policies.Coach)]
public class AlertsModel(ILoadAlertService alertas, ICurrentUser me) : PageModel
{
    public LoadAlertsPanelVm Painel { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct)
    {
        Painel = new LoadAlertsPanelVm(await alertas.OpenForCoachAsync(me.Id, 100, ct), MostrarAtleta: true);
    }

    /// <summary>Resolve o alerta. Com htmx devolve vazio (o cartão some).</summary>
    public async Task<IActionResult> OnPostResolverAsync(Guid alertId, CancellationToken ct)
    {
        if (!await alertas.ResolveAsync(me.Id, alertId, ct)) return NotFound();
        if (Request.Headers.ContainsKey("HX-Request"))
        {
            Response.Toast("Alerta resolvido.");
            return Content("", "text/html");
        }
        var volta = Request.Headers.Referer.ToString();
        return Url.IsLocalUrl(volta) ? LocalRedirect(volta) : RedirectToPage();
    }
}
