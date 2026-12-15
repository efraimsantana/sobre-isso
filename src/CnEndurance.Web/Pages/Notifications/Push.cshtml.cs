using System.ComponentModel.DataAnnotations;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Pages.Notifications;

/// <summary>
/// Inscrições Web Push do usuário logado. Chamado por wwwroot/js/notifications-push.js com o JSON de
/// <c>PushSubscription.toJSON()</c> e o token antiforgery no header RequestVerificationToken.
/// </summary>
public class PushModel(INotificationService notifications, ICurrentUser currentUser, IOptions<NotificationsOptions> options) : PageModel
{
    public sealed class InscricaoInput
    {
        [Required, Url, StringLength(1000)] public string Endpoint { get; set; } = "";
        [Required] public ChavesInput Keys { get; set; } = new();
    }

    public sealed class ChavesInput
    {
        [Required, StringLength(200)] public string P256dh { get; set; } = "";
        [Required, StringLength(100)] public string Auth { get; set; } = "";
    }

    public IActionResult OnGet() => NotFound();

    public async Task<IActionResult> OnPostAsync([FromBody] InscricaoInput? input, CancellationToken ct)
    {
        // Só serviços de push conhecidos: o servidor fará POST nesse endereço (evita SSRF).
        if (input is null || !ModelState.IsValid || !options.Value.EndpointPermitido(input.Endpoint))
            return BadRequest();
        await notifications.SaveSubscriptionAsync(currentUser.Id, input.Endpoint, input.Keys.P256dh, input.Keys.Auth,
            Request.Headers.UserAgent.ToString(), ct);
        return new NoContentResult();
    }

    public async Task<IActionResult> OnPostRemoverAsync([FromBody] InscricaoInput? input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input?.Endpoint)) return BadRequest();
        await notifications.RemoveSubscriptionAsync(currentUser.Id, input.Endpoint, ct);
        return new NoContentResult();
    }
}
