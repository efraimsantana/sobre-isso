using System.Net;
using Microsoft.Extensions.Options;
using WebPush;
using DomainPushSubscription = CnEndurance.Web.Domain.PushSubscription;

namespace CnEndurance.Web.Features.Notifications;

public enum PushResultado { Enviado, Expirado, Falha, Desligado }

/// <summary>Envia uma mensagem Web Push para uma inscrição. Substituído por um fake nos testes.</summary>
public interface IPushSender
{
    bool Habilitado { get; }
    Task<PushResultado> SendAsync(DomainPushSubscription inscricao, string payloadJson, CancellationToken ct = default);
}

/// <summary>Web Push com VAPID (pacote WebPush).</summary>
public sealed class WebPushSender(HttpClient http, IOptions<NotificationsOptions> options, ILogger<WebPushSender> logger) : IPushSender
{
    private readonly VapidOptions _vapid = options.Value.Vapid;
    private readonly WebPushClient _client = new(http);

    public bool Habilitado => _vapid.Configurado;

    public async Task<PushResultado> SendAsync(DomainPushSubscription inscricao, string payloadJson, CancellationToken ct = default)
    {
        if (!Habilitado) return PushResultado.Desligado;
        // Defesa em profundidade: inscrição gravada antes da lista de domínios (ou fora dela) não recebe POST e é removida.
        if (!options.Value.EndpointPermitido(inscricao.Endpoint)) return PushResultado.Expirado;
        try
        {
            var sub = new WebPush.PushSubscription(inscricao.Endpoint, inscricao.P256dh, inscricao.Auth);
            var vapid = new VapidDetails(_vapid.Subject, _vapid.PublicKey, _vapid.PrivateKey);
            await _client.SendNotificationAsync(sub, payloadJson, new Dictionary<string, object>
            {
                ["vapidDetails"] = vapid,
                ["TTL"] = 60 * 60 * 24, // 1 dia
            }, ct);
            return PushResultado.Enviado;
        }
        catch (WebPushException e) when (e.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
        {
            return PushResultado.Expirado;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Falha ao enviar Web Push para a inscrição {InscricaoId}", inscricao.Id);
            return PushResultado.Falha;
        }
    }
}
