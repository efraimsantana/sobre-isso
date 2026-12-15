using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Pages.Notifications;

/// <summary>Central de notificações (/notificacoes): lista, marcar lida/todas e contador do badge.</summary>
public class IndexModel(INotificationService notifications, ICurrentUser currentUser, IOptions<NotificationsOptions> options) : PageModel
{
    public List<Notification> Itens { get; private set; } = [];
    public int NaoLidas { get; private set; }
    /// <summary>Chave pública VAPID (base64url) para inscrever o aparelho; null = push desligado no servidor.</summary>
    public string? VapidPublicKey { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        Itens = await notifications.ListAsync(currentUser.Id, ct: ct);
        NaoLidas = await notifications.CountUnreadAsync(currentUser.Id, ct);
        VapidPublicKey = options.Value.Vapid.Configurado ? options.Value.Vapid.PublicKey : null;
    }

    /// <summary>GET /notificacoes?handler=Contador — badge da navegação (htmx).</summary>
    public async Task<IActionResult> OnGetContadorAsync(CancellationToken ct)
    {
        var total = await notifications.CountUnreadAsync(currentUser.Id, ct);
        return Partial("_Badge", total);
    }

    /// <summary>Marca uma notificação como lida (htmx devolve o item atualizado).</summary>
    public async Task<IActionResult> OnPostLidaAsync(Guid id, CancellationToken ct)
    {
        var n = await notifications.MarkReadAsync(currentUser.Id, id, ct);
        if (n is null) return NotFound();
        if (Request.Headers.ContainsKey("HX-Request"))
        {
            Response.Headers["HX-Trigger"] = "cn:notificacoes";
            return Partial("_Item", n);
        }
        return RedirectToPage();
    }

    /// <summary>Abre a notificação: marca como lida e vai para a URL (só caminhos locais).</summary>
    public async Task<IActionResult> OnPostAbrirAsync(Guid id, CancellationToken ct)
    {
        var n = await notifications.MarkReadAsync(currentUser.Id, id, ct);
        if (n is null) return NotFound();
        return !string.IsNullOrEmpty(n.Url) && Url.IsLocalUrl(n.Url) ? LocalRedirect(n.Url) : RedirectToPage();
    }

    public async Task<IActionResult> OnPostTodasAsync(CancellationToken ct)
    {
        await notifications.MarkAllReadAsync(currentUser.Id, ct);
        return RedirectToPage();
    }
}
