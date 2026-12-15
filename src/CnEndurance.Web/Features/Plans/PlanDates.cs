namespace CnEndurance.Web.Features.Plans;

/// <summary>
/// Regras de datas (puras, testadas) para copiar semana e aplicar plano. Semana = segunda a domingo.
/// </summary>
public static class PlanDates
{
    /// <summary>Segunda-feira da semana de <paramref name="d"/>.</summary>
    public static DateOnly InicioDaSemana(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    /// <summary>0 = segunda … 6 = domingo.</summary>
    public static int IndiceDia(DayOfWeek dia) => ((int)dia + 6) % 7;

    /// <summary>Dias da semana na ordem do calendário (segunda primeiro).</summary>
    public static readonly DayOfWeek[] DiasDaSemana =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    ];

    public static string RotuloDia(DayOfWeek d) => d switch
    {
        DayOfWeek.Monday => "Seg",
        DayOfWeek.Tuesday => "Ter",
        DayOfWeek.Wednesday => "Qua",
        DayOfWeek.Thursday => "Qui",
        DayOfWeek.Friday => "Sex",
        DayOfWeek.Saturday => "Sáb",
        _ => "Dom",
    };

    /// <summary>
    /// Copiar semana: a data equivalente na semana de destino (mesmo dia da semana). Origem e destino podem ser
    /// qualquer dia das semanas — ambos são normalizados para a segunda-feira.
    /// </summary>
    public static DateOnly DataNaSemanaDestino(DateOnly data, DateOnly semanaOrigem, DateOnly semanaDestino)
    {
        var origem = InicioDaSemana(semanaOrigem);
        var destino = InicioDaSemana(semanaDestino);
        return destino.AddDays(data.DayNumber - origem.DayNumber);
    }

    /// <summary>
    /// Data de um item do plano aplicado a partir de <paramref name="dataInicio"/>: a semana 1 é a semana (seg–dom) que
    /// contém a data de início. Ex.: início numa quarta → seg/ter da semana 1 caem antes do início.
    /// </summary>
    public static DateOnly DataDoItem(DateOnly dataInicio, int semana, DayOfWeek dia) =>
        InicioDaSemana(dataInicio).AddDays((semana - 1) * 7 + IndiceDia(dia));

    /// <summary>
    /// Itens do plano com a data de cada um. Semana parcial: itens que cairiam ANTES da data de início são pulados
    /// (o plano não preenche o passado). Itens de semanas fora de 1..<paramref name="numeroSemanas"/> são ignorados.
    /// </summary>
    public static IReadOnlyList<(T Item, DateOnly Data)> Expandir<T>(DateOnly dataInicio, int numeroSemanas, IEnumerable<T> itens,
        Func<T, int> semana, Func<T, DayOfWeek> dia, Func<T, int> ordem) =>
        itens
            .Where(i => semana(i) >= 1 && semana(i) <= numeroSemanas)
            .Select(i => (Item: i, Data: DataDoItem(dataInicio, semana(i), dia(i))))
            .Where(x => x.Data >= dataInicio)
            .OrderBy(x => x.Data).ThenBy(x => ordem(x.Item))
            .ToList();

    /// <summary>Última data coberta pelo plano (domingo da última semana).</summary>
    public static DateOnly Fim(DateOnly dataInicio, int numeroSemanas) => InicioDaSemana(dataInicio).AddDays(numeroSemanas * 7 - 1);
}
