namespace CnEndurance.Web.Features.Notifications;

/// <summary>
/// Configuração "Notifications" (appsettings / variáveis de ambiente <c>Notifications__Vapid__PublicKey</c> etc.).
/// Sem chaves VAPID o Web Push fica desligado (as notificações in-app continuam funcionando).
/// Gerar chaves: veja Features/Notifications/README.md.
/// </summary>
public sealed class NotificationsOptions
{
    public const string Section = "Notifications";

    public VapidOptions Vapid { get; set; } = new();
    public LembreteOptions Lembrete { get; set; } = new();

    /// <summary>
    /// Domínios aceitos como endpoint de inscrição Web Push (o próprio domínio ou subdomínios). O servidor faz POST
    /// nesse endereço: sem a lista, qualquer usuário logado faria o servidor chamar URLs arbitrárias (SSRF).
    /// Padrão: serviços de push do Chrome/Edge/Android (FCM), Firefox, Safari/iOS e Windows.
    /// </summary>
    public string[] DominiosPush { get; set; } =
        ["fcm.googleapis.com", "push.services.mozilla.com", "push.apple.com", "notify.windows.com"];

    /// <summary>Endpoint https em porta padrão e num domínio de <see cref="DominiosPush"/>.</summary>
    public bool EndpointPermitido(string? endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && string.IsNullOrEmpty(uri.UserInfo)
        && DominiosPush.Any(d => !string.IsNullOrWhiteSpace(d)
            && (uri.IdnHost.Equals(d, StringComparison.OrdinalIgnoreCase)
                || uri.IdnHost.EndsWith("." + d, StringComparison.OrdinalIgnoreCase)));
}

public sealed class VapidOptions
{
    /// <summary>"mailto:contato@seudominio" ou URL https do site (exigido pelos serviços de push).</summary>
    public string Subject { get; set; } = "mailto:nao-responda@cnendurance.app";
    public string? PublicKey { get; set; }
    public string? PrivateKey { get; set; }

    public bool Configurado => !string.IsNullOrWhiteSpace(PublicKey) && !string.IsNullOrWhiteSpace(PrivateKey);
}

public sealed class LembreteOptions
{
    /// <summary>Liga o job diário de lembrete do treino de amanhã.</summary>
    public bool Habilitado { get; set; } = true;
    /// <summary>Hora local (0–23) do envio.</summary>
    public int Hora { get; set; } = 19;
    /// <summary>Fuso IANA usado para "amanhã" e para a hora do envio.</summary>
    public string FusoHorario { get; set; } = "America/Sao_Paulo";
}
