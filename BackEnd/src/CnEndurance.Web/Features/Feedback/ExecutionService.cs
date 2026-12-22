using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Load;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Feedback;

public enum ResultadoTreino { Concluido, Parcial, NaoFiz }

/// <summary>Dados do registro já convertidos para o sistema métrico (a página lê com UnitFormatter).</summary>
public sealed class ExecutionInput
{
    public ResultadoTreino Resultado { get; set; } = ResultadoTreino.Concluido;
    public int? DistanciaM { get; set; }
    public int? DuracaoSeg { get; set; }
    public int? FcMedia { get; set; }
    public int? Rpe { get; set; }
    public int? Sensacao { get; set; }
    public bool TeveDor { get; set; }
    public string? DorLocal { get; set; }
    public int? DorIntensidade { get; set; }
    public string? Comentario { get; set; }
    public Dictionary<string, decimal> Metricas { get; set; } = [];
    public string? LinkAtividadeExterna { get; set; }
}

public sealed record FeedbackResult(bool Ok, bool NotFound, IReadOnlyDictionary<string, string> Erros)
{
    public static readonly FeedbackResult Sucesso = new(true, false, new Dictionary<string, string>());
    public static readonly FeedbackResult NaoEncontrado = new(false, true, new Dictionary<string, string>());
    public static FeedbackResult Invalido(Dictionary<string, string> erros) => new(false, false, erros);
    public static FeedbackResult Invalido(string campo, string erro) => new(false, false, new Dictionary<string, string> { [campo] = erro });
}

/// <summary>
/// Notificações do Feedback, chamadas DEPOIS do SaveChanges. Implementação: <see cref="FeedbackNotifier"/>
/// (execução → treinador que prescreveu; comentário → a outra parte; avaliação → atleta).
/// </summary>
public interface IFeedbackNotifier
{
    Task ExecutionRegisteredAsync(ScheduledWorkout workout, CancellationToken ct = default);
    Task CommentAddedAsync(ScheduledWorkout workout, WorkoutComment comment, CancellationToken ct = default);
    Task ReviewSavedAsync(ScheduledWorkout workout, CoachReview review, CancellationToken ct = default);
}

/// <summary>Registro da execução pelo atleta dono (§4.3, §5).</summary>
public sealed class ExecutionService(
    AppDbContext db,
    ICoachingAccess access,
    ILoadAlertService alerts,
    IFeedbackNotifier notifier,
    LoadClock clock)
{
    public const int MaxComentario = 4000;

    public async Task<FeedbackResult> RegisterAsync(Guid userId, Guid workoutId, ExecutionInput input, CancellationToken ct = default)
    {
        var workout = await db.ScheduledWorkouts.Include(w => w.Execution).SingleOrDefaultAsync(w => w.Id == workoutId, ct);
        if (workout is null || !access.CanRegisterExecution(userId, workout)) return FeedbackResult.NaoEncontrado;
        if (workout.Data > clock.Hoje())
            return FeedbackResult.Invalido("", "Esse treino ainda não chegou. Registre no dia (ou depois).");

        var erros = Validar(input, workout.Modalidade);
        if (erros.Count > 0) return FeedbackResult.Invalido(erros);

        if (input.Resultado == ResultadoTreino.NaoFiz)
        {
            if (workout.Execution is not null) db.WorkoutExecutions.Remove(workout.Execution);
            workout.Status = WorkoutStatus.Skipped;
            if (!string.IsNullOrWhiteSpace(input.Comentario))
                db.WorkoutComments.Add(new WorkoutComment { ScheduledWorkoutId = workout.Id, AutorId = userId, Texto = "Não fiz: " + input.Comentario.Trim() });
        }
        else
        {
            var e = workout.Execution ?? new WorkoutExecution { ScheduledWorkoutId = workout.Id };
            if (workout.Execution is null) db.WorkoutExecutions.Add(e);
            e.ConcluidoEm = clock.UtcNow;
            // Fortalecimento não tem distância (nem pace): só tempo, RPE e sensação (docs/PLANO-FORTALECIMENTO.md §5).
            e.DistanciaRealM = input.DistanciaM is > 0 && ModalidadeInfo.TemDistancia(workout.Modalidade) ? input.DistanciaM : null;
            e.DuracaoRealSeg = input.DuracaoSeg;
            e.PaceMedioSegKm = Domain.Units.UnitFormatter.CalcularPaceSegKm(e.DistanciaRealM, e.DuracaoRealSeg);
            e.FcMedia = input.FcMedia;
            e.Rpe = input.Rpe!.Value;
            e.Sensacao = input.Sensacao!.Value;
            e.TeveDor = input.TeveDor;
            e.DorLocal = input.TeveDor ? input.DorLocal?.Trim() : null;
            e.DorIntensidade = input.TeveDor ? input.DorIntensidade : null;
            e.Comentario = string.IsNullOrWhiteSpace(input.Comentario) ? null : input.Comentario.Trim();
            e.CargaSrpe = WorkoutExecution.CalcularCargaSrpe(e.Rpe, e.DuracaoRealSeg);
            e.MetricasEspecificas = MetricasModalidade.Filtrar(workout.Modalidade, input.Metricas);
            e.LinkAtividadeExterna = string.IsNullOrWhiteSpace(input.LinkAtividadeExterna) ? null : input.LinkAtividadeExterna.Trim();
            e.FonteDados = FonteDados.Manual;
            workout.Status = input.Resultado == ResultadoTreino.Parcial ? WorkoutStatus.Partial : WorkoutStatus.Completed;
        }
        workout.AtualizadoEm = clock.UtcNow;
        await db.SaveChangesAsync(ct);

        await alerts.OnExecutionRegisteredAsync(workout.Id, ct);
        await notifier.ExecutionRegisteredAsync(workout, ct);
        return FeedbackResult.Sucesso;
    }

    /// <summary>
    /// Desfaz o registro (concluído/parcial/não fiz): o treino volta a "planejado". Apaga a execução e a avaliação
    /// do treinador (que depende dela); mantém fotos e conversa. Sem notificação.
    /// </summary>
    public async Task<FeedbackResult> UndoAsync(Guid userId, Guid workoutId, CancellationToken ct = default)
    {
        var workout = await db.ScheduledWorkouts.Include(w => w.Execution).Include(w => w.Review)
            .SingleOrDefaultAsync(w => w.Id == workoutId, ct);
        if (workout is null || !access.CanRegisterExecution(userId, workout)) return FeedbackResult.NaoEncontrado;
        if (workout.Status == WorkoutStatus.Planned && workout.Execution is null) return FeedbackResult.Sucesso;

        if (workout.Review is not null) db.CoachReviews.Remove(workout.Review);
        if (workout.Execution is not null) db.WorkoutExecutions.Remove(workout.Execution);
        workout.Status = WorkoutStatus.Planned;
        workout.AtualizadoEm = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return FeedbackResult.Sucesso;
    }

    public static Dictionary<string, string> Validar(ExecutionInput i, Modalidade modalidade)
    {
        var erros = new Dictionary<string, string>();
        if (i.Comentario?.Length > MaxComentario) erros[nameof(i.Comentario)] = $"Comentário com no máximo {MaxComentario} caracteres.";
        if (i.Resultado == ResultadoTreino.NaoFiz) return erros;

        if (i.DuracaoSeg is not > 0) erros[nameof(i.DuracaoSeg)] = "Informe o tempo do treino (ex.: 45:00).";
        else if (i.DuracaoSeg > 24 * 3600) erros[nameof(i.DuracaoSeg)] = "Tempo acima de 24 h? Confere aí.";
        if (i.DistanciaM is < 0 or > 1_000_000) erros[nameof(i.DistanciaM)] = "Distância inválida.";
        if (i.FcMedia is not null and (< 30 or > 250)) erros[nameof(i.FcMedia)] = "FC média entre 30 e 250 bpm.";
        if (i.Rpe is not (>= 0 and <= 10)) erros[nameof(i.Rpe)] = "Escolha o esforço percebido (RPE de 0 a 10).";
        if (i.Sensacao is not (>= 1 and <= 5)) erros[nameof(i.Sensacao)] = "Como você se sentiu? Escolha de 1 a 5.";
        if (i.TeveDor)
        {
            if (string.IsNullOrWhiteSpace(i.DorLocal)) erros[nameof(i.DorLocal)] = "Onde doeu?";
            else if (i.DorLocal.Length > 120) erros[nameof(i.DorLocal)] = "Local da dor com no máximo 120 caracteres.";
            if (i.DorIntensidade is null) erros[nameof(i.DorIntensidade)] = "Qual a intensidade da dor (0 a 10)?";
            else if (i.DorIntensidade is not (>= 0 and <= 10)) erros[nameof(i.DorIntensidade)] = "Intensidade da dor de 0 a 10.";
        }
        if (i.LinkAtividadeExterna is { Length: > 0 } link
            && (link.Length > 500 || !Uri.TryCreate(link.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")))
            erros[nameof(i.LinkAtividadeExterna)] = "Link inválido (use http/https).";
        foreach (var (chave, valor) in i.Metricas)
        {
            var def = MetricasModalidade.Para(modalidade).FirstOrDefault(m => m.Chave == chave);
            if (def is not null && (valor < def.Min || valor > def.Max))
                erros["Metricas." + chave] = $"{def.Rotulo}: entre {def.Min} e {def.Max}.";
        }
        return erros;
    }
}

/// <summary>
/// Métrica específica de uma modalidade (gravada em WorkoutExecution.MetricasEspecificas, sempre em unidade métrica).
/// <paramref name="Prefixo"/> identifica o valor na linha resumida quando só a unidade não basta ("PN 225 W").
/// </summary>
public sealed record MetricaDef(string Chave, string Rotulo, string Unidade, decimal Min, decimal Max, string? Prefixo = null)
{
    public bool EhElevacao => Chave == MetricasModalidade.ElevacaoGanhoM;
}

/// <summary>
/// Métricas específicas previstas por modalidade (§4.0). Corrida (MVP) não tem nenhuma; ciclismo e natação
/// são descritos aqui — a tela mostra os campos só quando a modalidade prevê.
/// </summary>
public static class MetricasModalidade
{
    /// <summary>Ganho de elevação: gravado em metros, lido e exibido em m ou ft (unidade de quem vê).</summary>
    public const string ElevacaoGanhoM = "elevacaoGanhoM";

    private static readonly IReadOnlyDictionary<Modalidade, MetricaDef[]> Defs = new Dictionary<Modalidade, MetricaDef[]>
    {
        [Modalidade.Corrida] = [],
        [Modalidade.Ciclismo] =
        [
            new("potenciaMedia", "Potência média", "W", 0, 2500),
            new("potenciaNormalizada", "Potência normalizada", "W", 0, 2500, "PN"),
            new("cadenciaMedia", "Cadência média", "rpm", 0, 250),
            new(ElevacaoGanhoM, "Ganho de elevação", "m", 0, 10000, "elev."),
        ],
        [Modalidade.Natacao] =
        [
            new("bracadasPor25m", "Braçadas por 25 m", "", 0, 100),
        ],
        [Modalidade.Fortalecimento] = [],
    };

    public static IReadOnlyList<MetricaDef> Para(Modalidade m) => Defs.GetValueOrDefault(m) ?? [];

    public static Dictionary<string, decimal> Filtrar(Modalidade m, IReadOnlyDictionary<string, decimal> valores) =>
        Para(m).Where(d => valores.ContainsKey(d.Chave)).ToDictionary(d => d.Chave, d => valores[d.Chave]);
}
