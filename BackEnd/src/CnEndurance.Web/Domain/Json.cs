using System.Text.Json.Serialization;

namespace CnEndurance.Web.Domain;

// Tipos gravados em colunas jsonb (§4.6). Serializados com System.Text.Json (camelCase, enums como
// texto camelCase) por DomainJson.Options. A estrutura do treino é recursiva (repetição contém passos),
// o que o ToJson()/owned do EF não suporta — por isso usamos um ValueConverter (ver Data/JsonbConversion).

/// <summary>Estrutura do treino: formato único para catálogo, plano e treino prescrito.</summary>
public class EstruturaTreino
{
    public List<PassoTreino> Passos { get; set; } = [];
    public string? Observacoes { get; set; }
    /// <summary>Ciclismo: treino no rolo/indoor. Nulo = não informado (rua).</summary>
    public bool? Indoor { get; set; }
}

public enum TipoPasso { Aquecimento, Corrida, Tiro, Recuperacao, Repeticao, Desaquecimento, Descanso, Exercicio, Outro }

public class PassoTreino
{
    public TipoPasso Tipo { get; set; }
    /// <summary>Só para <see cref="TipoPasso.Repeticao"/>.</summary>
    public int? Vezes { get; set; }
    /// <summary>Sub-passos (só para repetição).</summary>
    public List<PassoTreino>? Passos { get; set; }
    public DuracaoPasso? Duracao { get; set; }
    public AlvoPasso? Alvo { get; set; }
    public string? Observacao { get; set; }
    /// <summary>Séries, repetições, carga e descanso. Só em <see cref="TipoPasso.Exercicio"/> (modalidade Fortalecimento).</summary>
    public ExercicioPrescrito? Exercicio { get; set; }
    /// <summary>Ciclismo: faixa de cadência em rpm, além do alvo principal (ex.: Z4 @ 85–95 rpm). Min == Max = valor único.</summary>
    public int? CadenciaMin { get; set; }
    public int? CadenciaMax { get; set; }
}

/// <summary>Exercício de força prescrito (docs/PLANO-FORTALECIMENTO.md §3). Carga sempre em kg.</summary>
public class ExercicioPrescrito
{
    /// <summary>Item da biblioteca de exercícios (fase F3). Nulo = nome livre.</summary>
    public Guid? ExercicioId { get; set; }
    public string Nome { get; set; } = "";
    public int Series { get; set; }
    /// <summary>"8-12" → 8 e 12; "10" → 10 e 10. Nulo quando o exercício é por tempo.</summary>
    public int? RepeticoesMin { get; set; }
    public int? RepeticoesMax { get; set; }
    /// <summary>Isometria ou exercício por tempo (prancha 45 s), em vez de repetições.</summary>
    public int? TempoSeg { get; set; }
    /// <summary>Unilateral: repetições/tempo valem para cada lado.</summary>
    public bool PorLado { get; set; }
    public CargaPrescrita? Carga { get; set; }
    /// <summary>Descanso entre séries, em segundos.</summary>
    public int? DescansoSeg { get; set; }
    /// <summary>"3-1-1-0" (excêntrica-pausa-concêntrica-pausa).</summary>
    public string? Cadencia { get; set; }

    /// <summary>Tempo médio de uma repetição, usado na estimativa de duração.</summary>
    public const int SegundosPorRepeticao = 3;

    /// <summary>séries × (reps × 3 s ou tempo) × (2 se por lado) + (séries − 1) × descanso.</summary>
    public int DuracaoEstimadaSeg()
    {
        var series = Math.Max(Series, 1);
        double porSerie = TempoSeg is int t and > 0
            ? t
            : ((RepeticoesMin ?? RepeticoesMax ?? 0) + (RepeticoesMax ?? RepeticoesMin ?? 0)) / 2.0 * SegundosPorRepeticao;
        if (PorLado) porSerie *= 2;
        var descanso = Math.Max(DescansoSeg ?? 0, 0);
        return (int)Math.Round(series * porSerie + (series - 1) * descanso, MidpointRounding.AwayFromZero);
    }
}

public enum TipoCarga { Livre, Kg, PercentualRm, PesoCorporal, Rpe, Rir }

public class CargaPrescrita
{
    public TipoCarga Tipo { get; set; }
    /// <summary>Kg (sempre quilos), % do RM, RPE ou RIR. Faixa quando Min &lt; Max.</summary>
    public decimal? Min { get; set; }
    public decimal? Max { get; set; }
}

public enum TipoDuracao { Tempo, Distancia, Livre }

public class DuracaoPasso
{
    public TipoDuracao Tipo { get; set; }
    /// <summary>Segundos (tempo) ou metros (distância). Nulo quando livre.</summary>
    public int? Valor { get; set; }
}

/// <summary>
/// Tipos de alvo (permitidos por modalidade em <see cref="ModalidadeInfo.AlvosPermitidos"/>).
/// Zona: no ciclismo é zona de POTÊNCIA (Coggan Z1–Z7, exibe W); nas demais, zona de pace/FC.
/// ZonaFc: zona de FREQUÊNCIA CARDÍACA (Z1–Z5, exibe só bpm), para prescrever bike por FC.
/// Potencia: % do FTP. Cadencia fica reservado (cadência é campo do passo). Pace100m: natação (futuro).
/// </summary>
public enum TipoAlvo { Zona, Pace, Fc, Rpe, Livre, Potencia, Cadencia, Pace100m, ZonaFc }

public class AlvoPasso
{
    public TipoAlvo Tipo { get; set; }
    /// <summary>Para zona e zona de FC: "Z4" ou faixa "Z1-Z2".</summary>
    public string? Valor { get; set; }
    /// <summary>Para pace (s/km), fc (bpm), rpe, potência (% do FTP): limite inferior.</summary>
    public int? Min { get; set; }
    public int? Max { get; set; }
}

/// <summary>Destinatários de um envio em massa.</summary>
public class DestinatariosEnvio
{
    public List<Guid> AtletaIds { get; set; } = [];
    public List<Guid> GrupoIds { get; set; } = [];
}

/// <summary>Modelo de zonas (padrão do treinador ou sobrescrita do atleta).</summary>
public class ModeloZonas
{
    public List<DefinicaoZona> Zonas { get; set; } = [];

    /// <summary>Modelo padrão de 5 zonas (§4.7 b). Pace em % do pace de limiar (maior = mais lento); FC em % da FC de referência.</summary>
    public static ModeloZonas Padrao() => new()
    {
        // Valores da tabela do plano. Pace: limites abertos em Z1 (> 129%) e Z5 (< 99%). FC: Z1 < 81%, Z5 >= 100%.
        Zonas =
        [
            new() { Codigo = "Z1", Nome = "Regenerativo",     PacePctMin = 129, PacePctMax = null, FcPctMin = null, FcPctMax = 81, FcMaxPctMin = 50, FcMaxPctMax = 60 },
            new() { Codigo = "Z2", Nome = "Aeróbico",         PacePctMin = 114, PacePctMax = 129,  FcPctMin = 81,   FcPctMax = 89, FcMaxPctMin = 60, FcMaxPctMax = 70 },
            new() { Codigo = "Z3", Nome = "Moderado",         PacePctMin = 106, PacePctMax = 113,  FcPctMin = 90,   FcPctMax = 93, FcMaxPctMin = 70, FcMaxPctMax = 80 },
            new() { Codigo = "Z4", Nome = "Limiar",           PacePctMin = 99,  PacePctMax = 105,  FcPctMin = 94,   FcPctMax = 99, FcMaxPctMin = 80, FcMaxPctMax = 90 },
            new() { Codigo = "Z5", Nome = "VO2 / Anaeróbico", PacePctMin = null, PacePctMax = 99,  FcPctMin = 100,  FcPctMax = null, FcMaxPctMin = 90, FcMaxPctMax = 100 },
        ],
    };

    /// <summary>
    /// Ciclismo: 7 zonas Coggan por % do FTP (docs/PLANO-CICLISMO.md §3.1). FC (% da FC de limiar) só em Z1–Z5;
    /// % da FC máx/reserva por aproximação usual. Z6/Z7 não têm faixa de FC.
    /// </summary>
    public static ModeloZonas PadraoCiclismo() => new()
    {
        Zonas =
        [
            new() { Codigo = "Z1", Nome = "Recuperação ativa",     PotenciaPctMin = null, PotenciaPctMax = 55,   FcPctMin = null, FcPctMax = 68,   FcMaxPctMin = 50, FcMaxPctMax = 60 },
            new() { Codigo = "Z2", Nome = "Endurance",             PotenciaPctMin = 56,   PotenciaPctMax = 75,   FcPctMin = 69,   FcPctMax = 83,   FcMaxPctMin = 60, FcMaxPctMax = 70 },
            new() { Codigo = "Z3", Nome = "Tempo",                 PotenciaPctMin = 76,   PotenciaPctMax = 90,   FcPctMin = 84,   FcPctMax = 94,   FcMaxPctMin = 70, FcMaxPctMax = 80 },
            new() { Codigo = "Z4", Nome = "Limiar",                PotenciaPctMin = 91,   PotenciaPctMax = 105,  FcPctMin = 95,   FcPctMax = 105,  FcMaxPctMin = 80, FcMaxPctMax = 90 },
            new() { Codigo = "Z5", Nome = "VO2máx",                PotenciaPctMin = 106,  PotenciaPctMax = 120,  FcPctMin = 106,  FcPctMax = null, FcMaxPctMin = 90, FcMaxPctMax = 100 },
            new() { Codigo = "Z6", Nome = "Capacidade anaeróbica", PotenciaPctMin = 121,  PotenciaPctMax = 150 },
            new() { Codigo = "Z7", Nome = "Neuromuscular",         PotenciaPctMin = 151,  PotenciaPctMax = null },
        ],
    };

    /// <summary>Modelo padrão da modalidade (sem sobrescrita do atleta nem modelo do treinador).</summary>
    public static ModeloZonas PadraoDe(Modalidade modalidade) =>
        modalidade == Modalidade.Ciclismo ? PadraoCiclismo() : Padrao();
}

public class DefinicaoZona
{
    public string Codigo { get; set; } = "";
    public string Nome { get; set; } = "";
    /// <summary>% do pace de limiar (tempo por km; maior % = mais lento). Min = lado rápido, Max = lado lento. Nulo = aberto.</summary>
    public decimal? PacePctMin { get; set; }
    public decimal? PacePctMax { get; set; }
    /// <summary>% da FC de limiar (MetodoFc.Limiar). Nulo = aberto.</summary>
    public decimal? FcPctMin { get; set; }
    public decimal? FcPctMax { get; set; }
    /// <summary>% da FC máxima (MetodoFc.PercentualMax) ou da FC de reserva (MetodoFc.Karvonen).</summary>
    public decimal? FcMaxPctMin { get; set; }
    public decimal? FcMaxPctMax { get; set; }
    /// <summary>Ciclismo: % do FTP. Nulo = aberto (Z1 sem mínimo, Z7 sem máximo).</summary>
    public decimal? PotenciaPctMin { get; set; }
    public decimal? PotenciaPctMax { get; set; }
}

public static class DomainJson
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase) },
    };
}
