namespace CnEndurance.Web.Domain;

/// <summary>Prova ou objetivo do atleta (§4.4). Compartilhado entre os treinadores ativos.</summary>
public class AthleteGoal
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid AthleteId { get; set; }
    public ApplicationUser Athlete { get; set; } = null!;
    public GoalTipo Tipo { get; set; } = GoalTipo.Prova;
    public ModalidadeProva Modalidade { get; set; } = ModalidadeProva.Corrida;
    public string Nome { get; set; } = "";
    public DateOnly? Data { get; set; }
    public int? DistanciaM { get; set; }
    public int? TempoAlvoSeg { get; set; }
    public string? Local { get; set; }
    public GoalPrioridade Prioridade { get; set; } = GoalPrioridade.B;
    /// <summary>
    /// Resultado (preenchido após a prova). Colunas resultado_tempo_seg / resultado_comentario. Sempre presente
    /// (dependente obrigatório, campos nulos = sem resultado) para o EF não precisar adivinhar se ele existe.
    /// </summary>
    public GoalResultado Resultado { get; set; } = new();
    public Guid CriadoPorId { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

public class GoalResultado
{
    public int? TempoSeg { get; set; }
    public string? Comentario { get; set; }
}
