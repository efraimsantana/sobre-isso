using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Load;

namespace CnEndurance.Tests.Unit;

public class LoadCalculatorTests
{
    private static LoadWorkout T(DateOnly data, WorkoutStatus status, int? distReal = null, int? durReal = null, int carga = 0,
        int? distPlan = null, Modalidade mod = Modalidade.Corrida) =>
        new(Guid.NewGuid(), data, mod, status, distPlan, null, distReal, durReal, carga);

    [Theory]
    [InlineData(5, 3600, 300)]   // 5 × 60 min
    [InlineData(7, 2700, 315)]   // 7 × 45 min
    [InlineData(0, 3600, 0)]
    [InlineData(10, 90, 15)]     // 10 × 1,5 min
    [InlineData(3, 610, 31)]     // 3 × 10,1666 min = 30,5 → arredonda para 31
    public void Srpe_EhRpeVezesMinutos(int rpe, int segundos, int esperado) =>
        Assert.Equal(esperado, WorkoutExecution.CalcularCargaSrpe(rpe, segundos));

    [Fact]
    public void Srpe_SemDuracao_EhZero() => Assert.Equal(0, WorkoutExecution.CalcularCargaSrpe(8, null));

    [Theory]
    [InlineData("2026-12-14", "2026-12-14")] // segunda
    [InlineData("2026-12-17", "2026-12-14")] // quinta
    [InlineData("2026-12-20", "2026-12-14")] // domingo
    public void InicioSemana_EhSegunda(string data, string esperado) =>
        Assert.Equal(DateOnly.Parse(esperado), LoadCalculator.InicioSemana(DateOnly.Parse(data)));

    [Fact]
    public void Semana_SomaCargaEVolumeRealizado_PorModalidade_EPlanejadoDeTodos()
    {
        var seg = new DateOnly(2026, 12, 14);
        var semana = LoadCalculator.Resumir(seg,
        [
            T(seg, WorkoutStatus.Completed, 10000, 3600, 300, distPlan: 10000),
            T(seg.AddDays(2), WorkoutStatus.Partial, 5000, 1800, 120, distPlan: 8000),
            T(seg.AddDays(3), WorkoutStatus.Skipped, distPlan: 6000),
            T(seg.AddDays(4), WorkoutStatus.Completed, 30000, 3600, 240, distPlan: 30000, mod: Modalidade.Ciclismo),
        ]);
        Assert.Equal(4, semana.TreinosPlanejados);
        Assert.Equal(3, semana.TreinosRealizados);
        Assert.Equal(660, semana.CargaSrpe);                       // carga soma todas as modalidades
        Assert.Equal(15000, semana.VolumeReal(Modalidade.Corrida)); // volume separado por modalidade
        Assert.Equal(24000, semana.VolumePlanejado(Modalidade.Corrida));
        Assert.Equal(0, semana.VolumeReal(Modalidade.Ciclismo));    // ciclismo é medido em tempo; km só informativo
        Assert.Equal(3600, semana.MedidaReal(Modalidade.Ciclismo));
        Assert.Equal(30000, semana.DistanciaInformativa(Modalidade.Ciclismo));
        Assert.Equal(9000, semana.DuracaoRealSeg);
    }

    [Fact]
    public void Semanas_PreencheSemanasSemTreino()
    {
        var seg = new DateOnly(2026, 11, 23);
        var semanas = LoadCalculator.Semanas([T(seg.AddDays(15), WorkoutStatus.Completed, 8000, 2400, 200)], seg, seg.AddDays(21));
        Assert.Equal(4, semanas.Count);
        Assert.Equal([0, 0, 200, 0], semanas.Select(s => s.CargaSrpe));
    }

    [Fact]
    public void EstimarPlanejado_SomaPassosEMultiplicaRepeticoes()
    {
        var e = new EstruturaTreino
        {
            Passos =
            [
                new() { Tipo = TipoPasso.Aquecimento, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 900 } },
                new()
                {
                    Tipo = TipoPasso.Repeticao, Vezes = 6, Passos =
                    [
                        new() { Tipo = TipoPasso.Tiro, Duracao = new() { Tipo = TipoDuracao.Distancia, Valor = 800 } },
                        new() { Tipo = TipoPasso.Recuperacao, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 120 } },
                    ],
                },
                new() { Tipo = TipoPasso.Desaquecimento, Duracao = new() { Tipo = TipoDuracao.Distancia, Valor = 2000 } },
                new() { Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = TipoDuracao.Livre } },
            ],
        };
        var (dist, dur) = LoadCalculator.EstimarPlanejado(e);
        Assert.Equal(6 * 800 + 2000, dist);
        Assert.Equal(900 + 6 * 120, dur);
        Assert.Equal((null, null), LoadCalculator.EstimarPlanejado(new EstruturaTreino()));
    }
}
