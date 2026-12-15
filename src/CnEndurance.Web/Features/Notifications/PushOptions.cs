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
