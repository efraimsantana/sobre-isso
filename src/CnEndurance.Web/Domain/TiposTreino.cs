namespace CnEndurance.Web.Domain;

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
        };

    public static bool EhValido(Modalidade modalidade, TipoTreino tipo) =>
        PorModalidade.TryGetValue(modalidade, out var tipos) && tipos.Contains(tipo);

    public static string Rotulo(TipoTreino tipo) => tipo switch
    {
        TipoTreino.Longao => "Longão",
        TipoTreino.TempoRun => "Tempo Run",
        _ => tipo.ToString(),
    };

    /// <summary>Cor da etiqueta no calendário (§11.3).</summary>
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
        _ => "#525252",
    };
}
