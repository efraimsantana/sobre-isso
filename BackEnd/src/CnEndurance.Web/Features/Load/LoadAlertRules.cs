using System.Globalization;
using CnEndurance.Web.Domain;

namespace CnEndurance.Web.Features.Load;

/// <summary>
/// Limiares dos alertas (§4.7 c). Seção "Load:Alertas". Valores padrão do plano.
/// O plano prevê limiares por treinador: hoje são globais (ver README — pendência).
/// </summary>
public sealed class LoadAlertOptions
{
    public const string Section = "Load:Alertas";

    /// <summary>Aumento (%) da semana sobre a média das semanas anteriores que gera alerta.</summary>
    public int PercentualAumento { get; set; } = 15;
    /// <summary>Quantas semanas anteriores formam a média de referência.</summary>
    public int SemanasBase { get; set; } = 3;
    /// <summary>Mínimo de semanas-base com treino realizado para comparar (evita alerta em quem está começando).</summary>
    public int MinimoSemanasComDados { get; set; } = 2;
    /// <summary>Treinos seguidos não realizados que geram alerta.</summary>
    public int SequenciaNaoRealizados { get; set; } = 3;
    /// <summary>Liga o recálculo diário em segundo plano (desligado no ambiente "Testing").</summary>
    public bool RecalculoDiarioHabilitado { get; set; } = true;
    /// <summary>Hora local (0–23) do recálculo diário.</summary>
    public int HoraRecalculo { get; set; } = 5;
}

/// <summary>Alerta candidato calculado pelas regras (ainda sem destinatário).</summary>
public sealed record AlertCandidate(LoadAlertTipo Tipo, string Detalhe, DateOnly Referencia);

/// <summary>Regras puras de alerta (§4.7 c). "É um apoio à decisão, não diagnóstico."</summary>
public static class LoadAlertRules
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>
    /// Aumento brusco: semana <paramref name="atual"/> &gt; média das <c>SemanasBase</c> anteriores × (1 + %).
    /// <paramref name="anteriores"/> são as semanas imediatamente anteriores (qualquer ordem).
    /// Volume é comparado por modalidade, em distância (corrida) ou em tempo (ciclismo); carga (sRPE) no total.
    /// </summary>
    public static IReadOnlyList<AlertCandidate> AumentoBrusco(WeeklyLoad atual, IReadOnlyCollection<WeeklyLoad> anteriores, LoadAlertOptions opt)
    {
        var baseSemanas = anteriores.Where(s => s.Inicio < atual.Inicio).OrderByDescending(s => s.Inicio).Take(opt.SemanasBase).ToList();
        if (baseSemanas.Count < opt.SemanasBase) return [];
        var result = new List<AlertCandidate>();
        var semana = atual.Inicio.ToString("dd/MM", Br);

        // Carga (sRPE) total.
        if (Excede(atual.CargaSrpe, baseSemanas.Select(s => s.CargaSrpe).ToList(), opt, out var pctCarga))
            result.Add(new AlertCandidate(LoadAlertTipo.AumentoBruscoCarga,
                $"Carga (sRPE) da semana de {semana} está {pctCarga}% acima da média das {opt.SemanasBase} semanas anteriores ({atual.CargaSrpe} × {Media(baseSemanas.Select(s => s.CargaSrpe)):0}).",
                atual.Inicio));

        // Volume por modalidade (1 km nadando ≠ 1 km correndo).
        foreach (var modalidade in atual.VolumeRealM.Keys.Union(atual.DuracaoRealPorModalidade.Keys).OrderBy(m => m))
        {
            if (Excede(atual.MedidaReal(modalidade), baseSemanas.Select(s => s.MedidaReal(modalidade)).ToList(), opt, out var pctVol))
                result.Add(new AlertCandidate(LoadAlertTipo.AumentoBruscoVolume,
                    $"Volume de {NomeModalidade(modalidade)} da semana de {semana} está {pctVol}% acima da média das {opt.SemanasBase} semanas anteriores.",
                    atual.Inicio));
        }
        return result;
    }

    private static bool Excede(int atual, IReadOnlyList<int> baseValores, LoadAlertOptions opt, out int percentual)
    {
        percentual = 0;
        if (baseValores.Count(v => v > 0) < Math.Max(1, opt.MinimoSemanasComDados)) return false;
        var media = Media(baseValores);
        if (media <= 0) return false;
        var limite = media * (1 + opt.PercentualAumento / 100.0);
        if (atual <= limite) return false;
        percentual = (int)Math.Round((atual / media - 1) * 100, MidpointRounding.AwayFromZero);
        return true;
    }

    private static double Media(IEnumerable<int> valores)
    {
        var l = valores.ToList();
        return l.Count == 0 ? 0 : l.Average();
    }

    /// <summary>Não realizado = marcado "não fiz" ou planejado com data já passada sem registro.</summary>
    public static bool NaoRealizado(LoadWorkout t, DateOnly hoje) =>
        t.Status == WorkoutStatus.Skipped || (t.Status == WorkoutStatus.Planned && t.Data < hoje);

    /// <summary>
    /// <c>SequenciaNaoRealizados</c> treinos seguidos não realizados, contando do mais recente para trás
    /// (treinos de hoje ainda planejados e treinos futuros são ignorados). A referência é a data do primeiro
    /// treino da sequência — usada para não repetir o alerta da mesma sequência.
    /// </summary>
    public static AlertCandidate? SequenciaNaoRealizados(IEnumerable<LoadWorkout> treinos, DateOnly hoje, LoadAlertOptions opt)
    {
        var resolvidos = treinos
            .Where(t => t.Data < hoje || t.Status != WorkoutStatus.Planned)
            .Where(t => t.Data <= hoje)
            .OrderByDescending(t => t.Data)
            .ToList();
        var sequencia = resolvidos.TakeWhile(t => NaoRealizado(t, hoje)).ToList();
        if (sequencia.Count < opt.SequenciaNaoRealizados) return null;
        var primeiro = sequencia[^1].Data;
        return new AlertCandidate(LoadAlertTipo.SequenciaNaoRealizados,
            $"{sequencia.Count} treinos seguidos não realizados (desde {primeiro.ToString("dd/MM", Br)}).",
            primeiro);
    }

    /// <summary>Dor relatada num treino (alerta imediato).</summary>
    public static AlertCandidate DorRelatada(string nomeTreino, DateOnly data, string? local, int? intensidade)
    {
        var partes = new List<string> { $"Dor relatada em \"{nomeTreino}\" ({data.ToString("dd/MM", Br)})" };
        if (!string.IsNullOrWhiteSpace(local)) partes.Add($"local: {local.Trim()}");
        if (intensidade is not null) partes.Add($"intensidade {intensidade}/10");
        return new AlertCandidate(LoadAlertTipo.DorRelatada, string.Join(" · ", partes) + ".", data);
    }

    public static string NomeModalidade(Modalidade m) => m switch
    {
        Modalidade.Natacao => "natação",
        Modalidade.Ciclismo => "ciclismo",
        Modalidade.Fortalecimento => "fortalecimento",
        _ => "corrida",
    };

    public static string Titulo(LoadAlertTipo tipo) => tipo switch
    {
        LoadAlertTipo.AumentoBruscoVolume => "Aumento brusco de volume",
        LoadAlertTipo.AumentoBruscoCarga => "Aumento brusco de carga",
        LoadAlertTipo.DorRelatada => "Dor relatada",
        LoadAlertTipo.SequenciaNaoRealizados => "Treinos não realizados",
        _ => tipo.ToString(),
    };

    public static string Icone(LoadAlertTipo tipo) => tipo switch
    {
        LoadAlertTipo.DorRelatada => "bi-bandaid",
        LoadAlertTipo.SequenciaNaoRealizados => "bi-calendar-x",
        _ => "bi-graph-up-arrow",
    };
}
