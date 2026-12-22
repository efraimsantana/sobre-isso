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

    public static string NomeTipo(TipoTreino t) => TiposTreino.Rotulo(t);

    /// <summary>Nome do ritmo médio: "Velocidade média" no ciclismo, "Pace médio" nas demais.</summary>
    public static string RotuloRitmo(Modalidade m) => m == Modalidade.Ciclismo ? "Velocidade média" : "Pace médio";

    /// <summary>Sufixo do campo da métrica na unidade do usuário (elevação: m ou ft).</summary>
    public static string SufixoMetrica(MetricaDef def, UnidadeDistancia unidade) =>
        def.EhElevacao ? UnitFormatter.SufixoElevacao(unidade) : def.Unidade;

    /// <summary>Valor da métrica com unidade: "210 W", "88 rpm", "850 m" / "2.789 ft".</summary>
    public static string FormatarMetrica(MetricaDef def, decimal valor, UnidadeDistancia unidade) =>
        def.EhElevacao
            ? UnitFormatter.FormatarElevacao((int)Math.Round(valor, MidpointRounding.AwayFromZero), unidade)
            : $"{valor.ToString("0.#", UnitFormatter.Cultura)} {def.Unidade}".TrimEnd();

    /// <summary>Mensagem de valor fora do limite, na unidade do usuário.</summary>
    public static string ErroLimite(MetricaDef def, UnidadeDistancia unidade) =>
        $"{def.Rotulo}: entre {FormatarMetrica(def, def.Min, unidade)} e {FormatarMetrica(def, def.Max, unidade)}.";

    /// <summary>
    /// Ciclismo: linha resumida da lista ("30,0 km/h · 210 W · PN 225 W · 88 rpm · elev. 850 m").
    /// Nulo nas outras modalidades ou quando não há nada a mostrar.
    /// </summary>
    public static string? ResumoMetricas(Modalidade modalidade, int? paceSegKm, IReadOnlyDictionary<string, decimal>? metricas, UnidadeDistancia unidade)
    {
        if (modalidade != Modalidade.Ciclismo) return null;
        var partes = new List<string>();
        if (paceSegKm is int p and > 0) partes.Add(UnitFormatter.FormatarRitmo(modalidade, p, unidade));
        foreach (var def in MetricasModalidade.Para(modalidade))
            if (metricas is not null && metricas.TryGetValue(def.Chave, out var valor))
                partes.Add((def.Prefixo is null ? "" : def.Prefixo + " ") + FormatarMetrica(def, valor, unidade));
        return partes.Count == 0 ? null : string.Join(" · ", partes);
    }
}
