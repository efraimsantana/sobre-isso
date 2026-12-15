namespace CnEndurance.Web.Domain;

/// <summary>Vínculo / solicitação atleta ↔ treinador (§4.1). Índice único parcial para Pending/Active por par.</summary>
public class CoachingRelationship
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid AthleteId { get; set; }
    public ApplicationUser Athlete { get; set; } = null!;
    public Guid CoachId { get; set; }
    public ApplicationUser Coach { get; set; } = null!;
    public CoachingStatus Status { get; set; } = CoachingStatus.Pending;
    public CoachingOrigem Origem { get; set; } = CoachingOrigem.Busca;
    public List<Modalidade> Modalidades { get; set; } = [Modalidade.Corrida];
    /// <summary>Texto livre, ex.: "Fortalecimento", "Maratona".</summary>
    public string? Foco { get; set; }
    public string? MensagemSolicitacao { get; set; }
    public DateTime SolicitadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? RespondidoEm { get; set; }
    public DateTime? EncerradoEm { get; set; }
}

public class AthleteGroup : ICoachOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CoachId { get; set; }
    public ApplicationUser Coach { get; set; } = null!;
    public string Nome { get; set; } = "";
    public string? Cor { get; set; }
    public string? Descricao { get; set; }
    public List<AthleteGroupMember> Membros { get; set; } = [];
}

public class AthleteGroupMember
{
    public Guid GroupId { get; set; }
    public AthleteGroup Group { get; set; } = null!;
    public Guid AthleteId { get; set; }
    public ApplicationUser Athlete { get; set; } = null!;
    public DateTime AdicionadoEm { get; set; } = DateTime.UtcNow;
}
