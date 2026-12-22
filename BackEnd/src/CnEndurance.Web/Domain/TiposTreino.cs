namespace CnEndurance.Web.Domain;

/// <summary>Características de cada modalidade.</summary>
public static class ModalidadeInfo
{
    /// <summary>Medida em distância (volume em metros, pace). Fortalecimento não: só sessões, tempo e sRPE.</summary>
    /// <summary>Ciclismo também registra distância (informativa); o volume dele é medido em tempo (<see cref="Volume"/>).</summary>
    public static bool TemDistancia(Modalidade modalidade) => modalidade != Modalidade.Fortalecimento;

    /// <summary>Medida do volume semanal: distância (corrida, natação), tempo (ciclismo) ou nenhuma (fortalecimento).</summary>
    public static TipoVolume Volume(Modalidade modalidade) => modalidade switch
    {
        Modalidade.Ciclismo => TipoVolume.Tempo,
        Modalidade.Fortalecimento => TipoVolume.Nenhum,
        _ => TipoVolume.Distancia,
    };

    /// <summary>Maior zona do modelo da modalidade: Z7 no ciclismo (Coggan), Z5 nas demais.</summary>
    public static int ZonaMaxima(Modalidade modalidade) => modalidade == Modalidade.Ciclismo ? 7 : 5;

    /// <summary>Maior zona de FC (alvo <see cref="TipoAlvo.ZonaFc"/>): Z5 em todas as modalidades.</summary>
    public const int ZonaFcMaxima = 5;

    /// <summary>
    /// Alvos que o editor oferece e o validador aceita. Ciclismo: zona de potência, %FTP, zona de FC, FC, RPE, livre (sem pace).
    /// Fortalecimento não usa alvo (carga fica no exercício).
    /// </summary>
    public static IReadOnlyList<TipoAlvo> AlvosPermitidos(Modalidade modalidade) => modalidade switch
    {
        Modalidade.Ciclismo => [TipoAlvo.Zona, TipoAlvo.Potencia, TipoAlvo.ZonaFc, TipoAlvo.Fc, TipoAlvo.Rpe, TipoAlvo.Livre],
        _ => [TipoAlvo.Zona, TipoAlvo.Pace, TipoAlvo.Fc, TipoAlvo.Rpe, TipoAlvo.Livre],
    };

    /// <summary>Rótulo do alvo no editor e nas telas, por modalidade ("Zona de potência" no ciclismo).</summary>
    public static string RotuloAlvo(TipoAlvo tipo, Modalidade modalidade) => (tipo, modalidade) switch
    {
        (TipoAlvo.Zona, Modalidade.Ciclismo) => "Zona de potência",
        (TipoAlvo.Zona, _) => "Zona",
        (TipoAlvo.Potencia, _) => "Potência (%FTP)",
        (TipoAlvo.ZonaFc, _) => "Zona de FC",
        (TipoAlvo.Fc, _) => "FC (bpm)",
        (TipoAlvo.Pace, _) => "Pace",
        (TipoAlvo.Rpe, _) => "RPE",
        (TipoAlvo.Livre, _) => "Livre",
        _ => tipo.ToString(),
    };

    /// <summary>Faixa válida de potência prescrita, em % do FTP.</summary>
    public const int PotenciaPctMin = 30, PotenciaPctMax = 200;
    /// <summary>Faixa válida de cadência prescrita, em rpm.</summary>
    public const int CadenciaMin = 30, CadenciaMax = 150;
    /// <summary>Faixa válida de FTP cadastrado, em watts.</summary>
    public const int FtpMin = 50, FtpMax = 600;
}

/// <summary>Tipos de treino válidos por modalidade (§4.0) e rótulos de exibição.</summary>
public static class TiposTreino
{
    public static readonly IReadOnlyDictionary<Modalidade, IReadOnlyList<TipoTreino>> PorModalidade =
        new Dictionary<Modalidade, IReadOnlyList<TipoTreino>>
        {
            [Modalidade.Corrida] =
            [
                TipoTreino.Rodagem, TipoTreino.Regenerativo, TipoTreino.Longao, TipoTreino.Intervalado,
                TipoTreino.TempoRun, TipoTreino.Fartlek, TipoTreino.Subida, TipoTreino.Prova,
                TipoTreino.Fortalecimento, TipoTreino.Descanso,
            ],
            [Modalidade.Ciclismo] =
            [
                TipoTreino.Recuperacao, TipoTreino.Endurance, TipoTreino.PedalLongo, TipoTreino.PedalTempo,
                TipoTreino.SweetSpot, TipoTreino.Limiar, TipoTreino.Vo2Max, TipoTreino.Sprint, TipoTreino.ProvaCiclismo,
                TipoTreino.Descanso,
            ],
            [Modalidade.Natacao] = [TipoTreino.Fortalecimento, TipoTreino.Descanso],
            [Modalidade.Fortalecimento] =
            [
                TipoTreino.Forca, TipoTreino.Hipertrofia, TipoTreino.ResistenciaMuscular, TipoTreino.Potencia,
                TipoTreino.Core, TipoTreino.Mobilidade, TipoTreino.Funcional, TipoTreino.Prevencao, TipoTreino.Descanso,
            ],
        };

    public static bool EhValido(Modalidade modalidade, TipoTreino tipo) =>
        PorModalidade.TryGetValue(modalidade, out var tipos) && tipos.Contains(tipo);

    /// <summary>
    /// Modalidade de um treino a partir do tipo escolhido no formulário. Os tipos de força só existem em
    /// Fortalecimento e os de bike só em Ciclismo; os demais (inclusive Descanso e o Fortalecimento "rápido" da
    /// planilha de corrida) ficam em Corrida.
    /// </summary>
    public static Modalidade ModalidadeDe(TipoTreino tipo) => tipo switch
    {
        TipoTreino.Forca or TipoTreino.Hipertrofia or TipoTreino.ResistenciaMuscular or TipoTreino.Potencia
            or TipoTreino.Core or TipoTreino.Mobilidade or TipoTreino.Funcional or TipoTreino.Prevencao => Modalidade.Fortalecimento,
        TipoTreino.Recuperacao or TipoTreino.Endurance or TipoTreino.PedalLongo or TipoTreino.PedalTempo
            or TipoTreino.SweetSpot or TipoTreino.Limiar or TipoTreino.Vo2Max or TipoTreino.Sprint
            or TipoTreino.ProvaCiclismo => Modalidade.Ciclismo,
        _ => Modalidade.Corrida,
    };

    /// <summary>Tipo que existe em todas as modalidades (Descanso): a modalidade vem da escolha do formulário, não do tipo.</summary>
    public static bool EhCompartilhado(TipoTreino tipo) => tipo == TipoTreino.Descanso;

    /// <summary>
    /// Modalidade de um treino a partir do tipo e da modalidade escolhida no formulário. Tipo compartilhado (Descanso)
    /// fica na modalidade escolhida (Corrida se nenhuma); os demais sempre na modalidade do próprio tipo.
    /// </summary>
    public static Modalidade ModalidadeDe(TipoTreino tipo, Modalidade? escolhida) =>
        EhCompartilhado(tipo) ? escolhida ?? Modalidade.Corrida : ModalidadeDe(tipo);

    /// <summary>Tipos oferecidos no formulário de treino para a modalidade: os próprios e os compartilhados (Descanso, por último).</summary>
    public static IEnumerable<TipoTreino> NoFormulario(Modalidade modalidade) =>
        PorModalidade.TryGetValue(modalidade, out var tipos) ? tipos.Where(t => ModalidadeDe(t) == modalidade || EhCompartilhado(t)) : [];

    /// <summary>Grupos (modalidade → tipos) do seletor de tipo, só das modalidades habilitadas que têm tipos próprios.</summary>
    public static IReadOnlyList<(Modalidade Modalidade, IReadOnlyList<TipoTreino> Tipos)> GruposFormulario(IEnumerable<Modalidade> habilitadas) =>
        habilitadas.Select(m => (m, (IReadOnlyList<TipoTreino>)NoFormulario(m).ToList())).Where(g => g.Item2.Count > 0).ToList();

    public static string Rotulo(TipoTreino tipo) => tipo switch
    {
        TipoTreino.Longao => "Longão",
        TipoTreino.TempoRun => "Tempo Run",
        TipoTreino.Forca => "Força",
        TipoTreino.ResistenciaMuscular => "Resistência muscular",
        TipoTreino.Potencia => "Potência",
        TipoTreino.Funcional => "Funcional / Circuito",
        TipoTreino.Prevencao => "Prevenção",
        TipoTreino.Recuperacao => "Recuperação",
        TipoTreino.PedalLongo => "Longo",
        TipoTreino.PedalTempo => "Tempo",
        TipoTreino.SweetSpot => "Sweet Spot",
        TipoTreino.Vo2Max => "VO2máx",
        TipoTreino.Sprint => "Sprint / Anaeróbico",
        TipoTreino.ProvaCiclismo => "Prova",
        _ => tipo.ToString(),
    };

    public static string RotuloModalidade(Modalidade modalidade) => modalidade switch
    {
        Modalidade.Natacao => "Natação",
        _ => modalidade.ToString(),
    };

    /// <summary>Rótulo curto para escolhas segmentadas no celular ("Força" em vez de "Fortalecimento").</summary>
    public static string RotuloModalidadeCurto(Modalidade modalidade) => modalidade switch
    {
        Modalidade.Fortalecimento => "Força",
        _ => RotuloModalidade(modalidade),
    };

    /// <summary>Ícone Bootstrap da modalidade (seletor de modalidade do formulário e filtros).</summary>
    public static string IconeModalidade(Modalidade modalidade) => modalidade switch
    {
        Modalidade.Ciclismo => "bi-bicycle",
        Modalidade.Fortalecimento => "bi-heart-pulse",
        Modalidade.Natacao => "bi-water",
        _ => "bi-person-walking",
    };

    /// <summary>Cor da etiqueta no calendário (§11.3). Força em tons de verde-água/verde/ciano (DESIGN.md).</summary>
    public static string Cor(TipoTreino tipo) => tipo switch
    {
        TipoTreino.Regenerativo => "#94A3B8",
        TipoTreino.Rodagem => "#3B82F6",
        TipoTreino.Longao => "#8B5CF6",
        TipoTreino.TempoRun => "#F59E0B",
        TipoTreino.Intervalado => "#EF4444",
        TipoTreino.Fartlek => "#EAB308",
        TipoTreino.Subida => "#A16207",
        TipoTreino.Prova => "#FD5602",
        TipoTreino.Fortalecimento => "#14B8A6",
        TipoTreino.Descanso => "#525252",
        TipoTreino.Forca => "#0D9488",
        TipoTreino.Hipertrofia => "#059669",
        TipoTreino.ResistenciaMuscular => "#10B981",
        TipoTreino.Potencia => "#84CC16",
        TipoTreino.Core => "#2DD4BF",
        TipoTreino.Mobilidade => "#06B6D4",
        TipoTreino.Funcional => "#22C55E",
        TipoTreino.Prevencao => "#5EEAD4",
        // Ciclismo: família rosa/magenta/fúcsia (DESIGN.md), sempre com rótulo ao lado.
        TipoTreino.Recuperacao => "#F9A8D4",
        TipoTreino.Endurance => "#EC4899",
        TipoTreino.PedalLongo => "#BE185D",
        TipoTreino.PedalTempo => "#D946EF",
        TipoTreino.SweetSpot => "#C026D3",
        TipoTreino.Limiar => "#DB2777",
        TipoTreino.Vo2Max => "#A21CAF",
        TipoTreino.Sprint => "#F472B6",
        TipoTreino.ProvaCiclismo => "#E11D48",
        _ => "#525252",
    };
}
