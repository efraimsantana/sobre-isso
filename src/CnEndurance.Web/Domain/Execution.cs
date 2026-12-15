namespace CnEndurance.Web.Domain;

/// <summary>Execução registrada pelo atleta (1:1 com ScheduledWorkout, §4.3).</summary>
public class WorkoutExecution
{
    public Guid ScheduledWorkoutId { get; set; }
    public ScheduledWorkout ScheduledWorkout { get; set; } = null!;
    public DateTime ConcluidoEm { get; set; } = DateTime.UtcNow;
    public int? DistanciaRealM { get; set; }
    public int? DuracaoRealSeg { get; set; }
    public int? PaceMedioSegKm { get; set; }
    public int? FcMedia { get; set; }
    /// <summary>0–10.</summary>
    public int Rpe { get; set; }
    /// <summary>1–5 (😫 a 😄).</summary>
    public int Sensacao { get; set; }
    public bool TeveDor { get; set; }
    public string? DorLocal { get; set; }
    /// <summary>0–10.</summary>
    public int? DorIntensidade { get; set; }
    public string? Comentario { get; set; }
    /// <summary>sRPE = RPE × minutos. Use <see cref="CalcularCargaSrpe"/>.</summary>
    public int CargaSrpe { get; set; }
    /// <summary>Métricas por modalidade (jsonb) — vazio na corrida do MVP.</summary>
    public Dictionary<string, decimal> MetricasEspecificas { get; set; } = [];
    public string? LinkAtividadeExterna { get; set; }
    public FonteDados FonteDados { get; set; } = FonteDados.Manual;

    public static int CalcularCargaSrpe(int rpe, int? duracaoSeg) =>
        duracaoSeg is null ? 0 : (int)Math.Round(rpe * duracaoSeg.Value / 60.0, MidpointRounding.AwayFromZero);
}

public class WorkoutPhoto
{
    public const int MaxPorTreino = 5;
    public const long MaxBytesUpload = 10 * 1024 * 1024;

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ScheduledWorkoutId { get; set; }
    public ScheduledWorkout ScheduledWorkout { get; set; } = null!;
    public Guid UploadedById { get; set; }
    public string ChaveArquivo { get; set; } = "";
    public string ChaveMiniatura { get; set; } = "";
    public int Largura { get; set; }
    public int Altura { get; set; }
    public long TamanhoBytes { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

public class WorkoutComment
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ScheduledWorkoutId { get; set; }
    public ScheduledWorkout ScheduledWorkout { get; set; } = null!;
    public Guid AutorId { get; set; }
    public ApplicationUser Autor { get; set; } = null!;
    public string Texto { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? EditadoEm { get; set; }
}

/// <summary>Avaliação do treinador que prescreveu (1:1 com ScheduledWorkout).</summary>
public class CoachReview
{
    public Guid ScheduledWorkoutId { get; set; }
    public ScheduledWorkout ScheduledWorkout { get; set; } = null!;
    public Guid CoachId { get; set; }
    /// <summary>1–5.</summary>
    public int Nota { get; set; }
    public string? ComentarioAvaliacao { get; set; }
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}

public class LoadAlert
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid AthleteId { get; set; }
    public Guid CoachId { get; set; }
    public LoadAlertTipo Tipo { get; set; }
    public string Detalhe { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvidoEm { get; set; }
}
