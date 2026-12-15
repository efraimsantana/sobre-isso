using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;

namespace CnEndurance.Web.Features.Feedback;

/// <summary>Textos e ícones de exibição da feature (status, sensação, tipos).</summary>
public static class FeedbackUi
{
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

    public static string NomePasso(TipoPasso p) => p switch
    {
        TipoPasso.Aquecimento => "Aquecimento",
        TipoPasso.Corrida => "Corrida",
        TipoPasso.Tiro => "Tiro",
        TipoPasso.Recuperacao => "Recuperação",
        TipoPasso.Repeticao => "Repetir",
        TipoPasso.Desaquecimento => "Desaquecimento",
        TipoPasso.Descanso => "Descanso",
        TipoPasso.Exercicio => "Exercício",
        _ => "Outro",
    };

    public static string Duracao(DuracaoPasso? d, UnidadeDistancia unidade) => d switch
    {
        { Tipo: TipoDuracao.Tempo, Valor: int s } => UnitFormatter.FormatarDuracao(s),
        { Tipo: TipoDuracao.Distancia, Valor: int m } => UnitFormatter.FormatarDistanciaPasso(m, unidade),
        _ => "livre",
    };

    /// <summary>Alvo em texto simples (a versão com zona resolvida vem do _WorkoutStructure da Fase 2).</summary>
    public static string Alvo(AlvoPasso? a, UnidadeDistancia unidade) => a switch
    {
        { Tipo: TipoAlvo.Zona, Valor: { } z } => z,
        { Tipo: TipoAlvo.Pace, Min: int min, Max: int max } => UnitFormatter.FormatarFaixaPace(min, max, unidade),
        { Tipo: TipoAlvo.Pace, Min: int p } => UnitFormatter.FormatarPace(p, unidade),
        { Tipo: TipoAlvo.Fc, Min: int min, Max: int max } => $"{min}–{max} bpm",
        { Tipo: TipoAlvo.Fc, Min: int f } => $"{f} bpm",
        { Tipo: TipoAlvo.Rpe, Min: int r } => $"RPE {r}" + (a.Max is int rm && rm != r ? $"–{rm}" : ""),
        _ => "",
    };
}
