namespace CnEndurance.Web.Domain;

public enum StatusSolicitacaoTreinador { Pendente, Aprovada, Recusada, Cancelada }

/// <summary>
/// Pedido de um usuário para ganhar o papel de treinador; decidido por um Admin (docs/PLANO-APROVACAO-TREINADOR.md).
/// No máximo uma Pendente por usuário (índice único parcial). Pendente não expira; recusa não impede novo pedido.
/// </summary>
public class SolicitacaoTreinador
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    // Dados informados — copiados para o CoachProfile na aprovação.
    public string? Bio { get; set; }
    /// <summary>Opcional.</summary>
    public string? Cref { get; set; }
    public List<Modalidade> Modalidades { get; set; } = [Modalidade.Corrida];
    public string? Especialidades { get; set; }
    /// <summary>Experiência / por que quer ser treinador.</summary>
    public string? Mensagem { get; set; }

    public StatusSolicitacaoTreinador Status { get; set; } = StatusSolicitacaoTreinador.Pendente;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? DecididoEm { get; set; }
    /// <summary>Admin que decidiu (SetNull se a conta dele for excluída).</summary>
    public Guid? DecididoPorId { get; set; }
    public ApplicationUser? DecididoPor { get; set; }
    public string? MotivoRecusa { get; set; }
}
