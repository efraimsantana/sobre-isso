using System.ComponentModel.DataAnnotations.Schema;

namespace CnEndurance.Web.Domain;

/// <summary>Item do catálogo do treinador (§4.2).</summary>
public class WorkoutTemplate : ICoachOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CoachId { get; set; }
    public ApplicationUser Coach { get; set; } = null!;
    public Modalidade Modalidade { get; set; } = Modalidade.Corrida;
    public string Nome { get; set; } = "";
    public TipoTreino Tipo { get; set; }
    public string? Descricao { get; set; }
    public EstruturaTreino Estrutura { get; set; } = new();
    public int? DistanciaEstimadaM { get; set; }
    public int? DuracaoEstimadaSeg { get; set; }
    public List<string> Tags { get; set; } = [];
    public bool Arquivado { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Plano de N semanas (modelo reutilizável).</summary>
public class TrainingPlan : ICoachOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CoachId { get; set; }
    public ApplicationUser Coach { get; set; } = null!;
    public string Nome { get; set; } = "";
    public string? Descricao { get; set; }
    public int NumeroSemanas { get; set; }
    public string? Objetivo { get; set; }
    public List<string> Tags { get; set; } = [];
    public bool Arquivado { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public List<TrainingPlanItem> Itens { get; set; } = [];
}

/// <summary>Treino dentro de um plano (snapshot do catálogo).</summary>
public class TrainingPlanItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid PlanId { get; set; }
    public TrainingPlan Plan { get; set; } = null!;
    /// <summary>1..NumeroSemanas.</summary>
    public int Semana { get; set; }
    public DayOfWeek DiaSemana { get; set; }
    public int Ordem { get; set; }
    public Guid? TemplateId { get; set; }
    public Modalidade Modalidade { get; set; } = Modalidade.Corrida;
    public string Nome { get; set; } = "";
    public TipoTreino Tipo { get; set; }
    public string? Descricao { get; set; }
    public EstruturaTreino Estrutura { get; set; } = new();
}

/// <summary>Treino prescrito — o que aparece no calendário (§4.2).</summary>
public class ScheduledWorkout
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid AthleteId { get; set; }
    public ApplicationUser Athlete { get; set; } = null!;
    public Guid CoachId { get; set; }
    public ApplicationUser Coach { get; set; } = null!;
    public DateOnly Data { get; set; }
    public int Ordem { get; set; }
    public Guid? TemplateId { get; set; }
    public Guid? PlanAssignmentId { get; set; }
    public Guid? AssignmentBatchId { get; set; }
    public Modalidade Modalidade { get; set; } = Modalidade.Corrida;
    public string Nome { get; set; } = "";
    public TipoTreino Tipo { get; set; }
    public string? Descricao { get; set; }
    public EstruturaTreino Estrutura { get; set; } = new();
    public bool Customizado { get; set; }
    public string? NotaDoTreinador { get; set; }

    /// <summary>
    /// Treino cadastrado pelo próprio atleta (CoachId == AthleteId): só ele edita/exclui; treinadores veem só o resumo.
    /// Em consultas LINQ use <c>w.CoachId == w.AthleteId</c> (esta propriedade não é mapeada).
    /// </summary>
    [NotMapped]
    public bool CriadoPeloAtleta => CoachId == AthleteId;
    public WorkoutStatus Status { get; set; } = WorkoutStatus.Planned;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime AtualizadoEm { get; set; } = DateTime.UtcNow;

    public WorkoutExecution? Execution { get; set; }
    public CoachReview? Review { get; set; }
    public List<WorkoutPhoto> Photos { get; set; } = [];
    public List<WorkoutComment> Comments { get; set; } = [];
}

/// <summary>Registro de um envio em massa (permite desfazer).</summary>
public class AssignmentBatch
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CoachId { get; set; }
    public AssignmentBatchOrigem Origem { get; set; }
    public Guid? TemplateId { get; set; }
    public DestinatariosEnvio Destinatarios { get; set; } = new();
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

/// <summary>Aplicação de um plano a um atleta a partir de uma data.</summary>
public class PlanAssignment
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid PlanId { get; set; }
    public TrainingPlan Plan { get; set; } = null!;
    public Guid AthleteId { get; set; }
    public Guid CoachId { get; set; }
    public DateOnly DataInicio { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
