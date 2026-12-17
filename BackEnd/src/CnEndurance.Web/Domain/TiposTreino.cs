namespace CnEndurance.Web.Domain;

/// <summary>Características de cada modalidade.</summary>
public static class ModalidadeInfo
{
    /// <summary>Medida em distância (volume em metros, pace). Fortalecimento não: só sessões, tempo e sRPE.</summary>
    public static bool TemDistancia(Modalidade modalidade) => modalidade != Modalidade.Fortalecimento;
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
            [Modalidade.Ciclismo] = [TipoTreino.Fortalecimento, TipoTreino.Descanso],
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
    /// Fortalecimento; os demais (inclusive Descanso e o Fortalecimento "rápido" da planilha de corrida) ficam em Corrida.
    /// </summary>
    public static Modalidade ModalidadeDe(TipoTreino tipo) => tipo switch
    {
        TipoTreino.Forca or TipoTreino.Hipertrofia or TipoTreino.ResistenciaMuscular or TipoTreino.Potencia
            or TipoTreino.Core or TipoTreino.Mobilidade or TipoTreino.Funcional or TipoTreino.Prevencao => Modalidade.Fortalecimento,
        _ => Modalidade.Corrida,
    };

    /// <summary>Tipos oferecidos no formulário de treino para a modalidade (Descanso fica só no grupo de Corrida).</summary>
    public static IEnumerable<TipoTreino> NoFormulario(Modalidade modalidade) =>
        PorModalidade.TryGetValue(modalidade, out var tipos) ? tipos.Where(t => ModalidadeDe(t) == modalidade) : [];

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
        _ => tipo.ToString(),
    };

    public static string RotuloModalidade(Modalidade modalidade) => modalidade switch
    {
        Modalidade.Natacao => "Natação",
        _ => modalidade.ToString(),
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
        _ => "#525252",
    };
}
