using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;

namespace CnEndurance.Web.Features.Feedback;

/// <summary>Textos e ícones de exibição da feature (status, sensação, tipos).</summary>
public static class FeedbackUi
{
    /// <summary>Rótulo exibido no lugar do nome do treinador quando o treino foi cadastrado pelo próprio atleta.</summary>
    public const string TreinoProprio = "Treino próprio";

    private static readonly TimeZoneInfo Fuso = AcharFuso();

    private static TimeZoneInfo AcharFuso()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
    }

    /// <summary>Data/hora UTC do banco → "dd/MM HH:mm" no horário de Brasília.</summary>
    public static string HoraLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Fuso).ToString("dd/MM HH:mm", UnitFormatter.Cultura);

    public static readonly (int Valor, string Emoji, string Rotulo)[] Sensacoes =
    [
        (1, "😫", "Péssimo"),
        (2, "😕", "Ruim"),
        (3, "😐", "Normal"),
        (4, "🙂", "Bem"),
        (5, "😄", "Ótimo"),
    ];

    public static string Emoji(int sensacao) => Sensacoes.FirstOrDefault(s => s.Valor == sensacao).Emoji ?? "";
    public static string RotuloSensacao(int sensacao) => Sensacoes.FirstOrDefault(s => s.Valor == sensacao).Rotulo ?? "";

    /// <summary>Escala de esforço percebido (CR-10 adaptada).</summary>
    public static string RotuloRpe(int rpe) => rpe switch
    {
        0 => "Repouso",
        1 or 2 => "Muito leve",
        3 or 4 => "Leve",
        5 or 6 => "Moderado",
        7 or 8 => "Difícil",
        9 => "Muito difícil",
        _ => "Máximo",
    };

    public static (string Texto, string Icone, string Classe) Status(WorkoutStatus s) => s switch
    {
        WorkoutStatus.Completed => ("Concluído", "bi-check-circle-fill", "cn-status-completed"),
        WorkoutStatus.Partial => ("Parcial", "bi-circle-half", "cn-status-partial"),
        WorkoutStatus.Skipped => ("Não realizado", "bi-x-circle-fill", "cn-status-skipped"),
        _ => ("Planejado", "bi-circle", "text-muted"),
    };

    public static string NomeTipo(TipoTreino t) => t switch
    {
        TipoTreino.Longao => "Longão",
        TipoTreino.TempoRun => "Tempo Run",
        _ => t.ToString(),
    };
}
