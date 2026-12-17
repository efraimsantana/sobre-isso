using CnEndurance.Web.Domain;

namespace CnEndurance.Web.Features.Load;

/// <summary>Dados mínimos de um treino para o cálculo de carga (todas as modalidades, todos os treinadores).</summary>
public sealed record LoadWorkout(
    Guid Id,
    DateOnly Data,
    Modalidade Modalidade,
    WorkoutStatus Status,
    int? DistanciaPlanejadaM,
    int? DuracaoPlanejadaSeg,
    int? DistanciaRealM,
    int? DuracaoRealSeg,
    int CargaSrpe);

/// <summary>Resumo de uma semana (segunda a domingo).</summary>
public sealed record WeeklyLoad(
    DateOnly Inicio,
    int TreinosPlanejados,
    int TreinosRealizados,
    int CargaSrpe,
    int DuracaoPlanejadaSeg,
    int DuracaoRealSeg,
    IReadOnlyDictionary<Modalidade, int> VolumePlanejadoM,
    IReadOnlyDictionary<Modalidade, int> VolumeRealM)
{
    public DateOnly Fim => Inicio.AddDays(6);
    public int VolumePlanejado(Modalidade m) => VolumePlanejadoM.GetValueOrDefault(m);
    public int VolumeReal(Modalidade m) => VolumeRealM.GetValueOrDefault(m);
}

/// <summary>
/// Cálculo de carga (§4.7 c): sRPE por treino = RPE × minutos; carga semanal = soma do sRPE (todas as modalidades);
/// volume semanal = metros realizados, separado por modalidade. Funções puras — testadas em LoadCalculatorTests.
/// </summary>
public static class LoadCalculator
{
    /// <summary>Segunda-feira da semana da data.</summary>
    public static DateOnly InicioSemana(DateOnly data) => data.AddDays(-(((int)data.DayOfWeek + 6) % 7));

    public static bool FoiRealizado(WorkoutStatus status) => status is WorkoutStatus.Completed or WorkoutStatus.Partial;

    /// <summary>Semanas consecutivas de <paramref name="primeiraSemana"/> até <paramref name="ultimaSemana"/> (inclusive), mesmo sem treinos.</summary>
    public static IReadOnlyList<WeeklyLoad> Semanas(IEnumerable<LoadWorkout> treinos, DateOnly primeiraSemana, DateOnly ultimaSemana)
    {
        var inicio = InicioSemana(primeiraSemana);
        var fim = InicioSemana(ultimaSemana);
        var porSemana = treinos.GroupBy(t => InicioSemana(t.Data)).ToDictionary(g => g.Key, g => g.ToList());
        var result = new List<WeeklyLoad>();
        for (var s = inicio; s <= fim; s = s.AddDays(7))
            result.Add(Resumir(s, porSemana.GetValueOrDefault(s) ?? []));
        return result;
    }

    public static WeeklyLoad Resumir(DateOnly inicioSemana, IReadOnlyCollection<LoadWorkout> treinos)
    {
        var realizados = treinos.Where(t => FoiRealizado(t.Status)).ToList();
        return new WeeklyLoad(
            inicioSemana,
            TreinosPlanejados: treinos.Count,
            TreinosRealizados: realizados.Count,
            CargaSrpe: realizados.Sum(t => t.CargaSrpe),
            DuracaoPlanejadaSeg: treinos.Sum(t => t.DuracaoPlanejadaSeg ?? 0),
            DuracaoRealSeg: realizados.Sum(t => t.DuracaoRealSeg ?? 0),
            // Volume só das modalidades medidas em distância (fortalecimento entra só em sessões, tempo e sRPE).
            VolumePlanejadoM: treinos.Where(t => ModalidadeInfo.TemDistancia(t.Modalidade))
                .GroupBy(t => t.Modalidade).ToDictionary(g => g.Key, g => g.Sum(t => t.DistanciaPlanejadaM ?? 0)),
            VolumeRealM: realizados.Where(t => ModalidadeInfo.TemDistancia(t.Modalidade))
                .GroupBy(t => t.Modalidade).ToDictionary(g => g.Key, g => g.Sum(t => t.DistanciaRealM ?? 0)));
    }

    /// <summary>
    /// Estimativa simples do planejado a partir da estrutura (§4.6): soma passos por distância e por tempo
    /// (repetições multiplicadas). Passos "livres" não contam. Usa as estimativas do treino quando existirem.
    /// </summary>
    public static (int? DistanciaM, int? DuracaoSeg) EstimarPlanejado(EstruturaTreino? estrutura)
    {
        if (estrutura is null || estrutura.Passos.Count == 0) return (null, null);
        var (dist, dur) = Somar(estrutura.Passos);
        return (dist > 0 ? dist : null, dur > 0 ? dur : null);
    }

    private static (int Dist, int Dur) Somar(IEnumerable<PassoTreino> passos)
    {
        int dist = 0, dur = 0;
        foreach (var p in passos)
        {
            if (p.Tipo == TipoPasso.Repeticao && p.Passos is { Count: > 0 })
            {
                var (d, t) = Somar(p.Passos);
                var vezes = Math.Max(1, p.Vezes ?? 1);
                dist += d * vezes;
                dur += t * vezes;
                continue;
            }
            if (p.Exercicio is { } ex)
            {
                dur += ex.DuracaoEstimadaSeg();
                continue;
            }
            switch (p.Duracao)
            {
                case { Tipo: TipoDuracao.Distancia, Valor: int m }: dist += m; break;
                case { Tipo: TipoDuracao.Tempo, Valor: int s }: dur += s; break;
            }
        }
        return (dist, dur);
    }
}
