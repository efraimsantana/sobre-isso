namespace CnEndurance.Web.Domain;

public class Notification
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    /// <summary>Texto livre (ex.: "NovoTreino", "SolicitacaoVinculo"); constantes ficam em Features/Notifications.</summary>
    public string Tipo { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Mensagem { get; set; } = "";
    public string? Url { get; set; }
    public DateTime? LidaEm { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

public class PushSubscription
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string Endpoint { get; set; } = "";
    public string P256dh { get; set; } = "";
    public string Auth { get; set; } = "";
    public string? UserAgent { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
