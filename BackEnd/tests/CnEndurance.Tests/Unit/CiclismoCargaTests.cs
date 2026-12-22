using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Calendar;
using CnEndurance.Web.Features.Load;
using CnEndurance.Web.Pages.Load;

namespace CnEndurance.Tests.Unit;

/// <summary>Ciclismo na carga, nos alertas e no resumo da semana: volume em tempo, km de bike só informativo.</summary>
public class CiclismoCargaTests
{
    private static readonly DateOnly Atual = new(2026, 12, 14);
    private static readonly LoadAlertOptions Opt = new();

    private static LoadWorkout W(Modalidade mod, int? distPlan, int? durPlan, int? distReal, int? durReal,
        WorkoutStatus status = WorkoutStatus.Completed, int semanasAtras = 0) =>
        new(Guid.NewGuid(), Atual.AddDays(-7 * semanasAtras), mod, status, distPlan, durPlan, distReal, durReal, 0);

    private static WeeklyLoad Semana(int semanasAtras, int bikeSeg, int bikeM = 0, int corridaM = 0) =>
        LoadCalculator.Resumir(Atual.AddDays(-7 * semanasAtras),
        [
            W(Modalidade.Ciclismo, null, null, bikeM, bikeSeg, semanasAtras: semanasAtras),
            W(Modalidade.Corrida, null, null, corridaM, 3600, semanasAtras: semanasAtras),
        ]);

    // ---------- LoadCalculator ----------

    [Fact]
    public void Resumir_CiclismoEmTempo_CorridaEmMetros()
    {
        var s = LoadCalculator.Resumir(Atual,
        [
            W(Modalidade.Ciclismo, 40000, 7200, 42000, 6600),
            W(Modalidade.Ciclismo, null, 7200, null, 4800, WorkoutStatus.Partial),
            W(Modalidade.Ciclismo, null, 3600, null, null, WorkoutStatus.Skipped),
            W(Modalidade.Corrida, 10000, 3000, 9500, 2900),
        ]);

        Assert.Equal(18000, s.DuracaoPlanejada(Modalidade.Ciclismo));
        Assert.Equal(11400, s.DuracaoReal(Modalidade.Ciclismo));
        Assert.Equal(18000, s.MedidaPlanejada(Modalidade.Ciclismo));
        Assert.Equal(11400, s.MedidaReal(Modalidade.Ciclismo));
        Assert.False(s.VolumePlanejadoM.ContainsKey(Modalidade.Ciclismo));
        Assert.False(s.VolumeRealM.ContainsKey(Modalidade.Ciclismo));
        Assert.Equal(42000, s.DistanciaInformativa(Modalidade.Ciclismo));

        Assert.Equal(10000, s.MedidaPlanejada(Modalidade.Corrida));
        Assert.Equal(9500, s.MedidaReal(Modalidade.Corrida));
        Assert.Equal(2900, s.DuracaoReal(Modalidade.Corrida));
        Assert.Equal(0, s.DistanciaInformativa(Modalidade.Corrida));
        Assert.Equal(14300, s.DuracaoRealSeg); // total continua somando todas as modalidades
    }

    [Fact]
    public void Medida_Fortalecimento_NaoTemVolume()
    {
        var s = LoadCalculator.Resumir(Atual, [W(Modalidade.Fortalecimento, null, 2700, null, 2700)]);
        Assert.Equal(0, s.MedidaReal(Modalidade.Fortalecimento));
        Assert.Equal(2700, s.DuracaoReal(Modalidade.Fortalecimento));
    }

    // ---------- LoadAlertRules ----------

    [Fact]
    public void Alerta_CiclismoComparaTempo()
    {
        var anteriores = new[] { Semana(1, 10000), Semana(2, 10000), Semana(3, 10000) };
        var a = Assert.Single(LoadAlertRules.AumentoBrusco(Semana(0, 12200), anteriores, Opt));
        Assert.Equal(LoadAlertTipo.AumentoBruscoVolume, a.Tipo);
        Assert.StartsWith("Volume de ciclismo da semana de 14/12 está 22% acima", a.Detalhe);
        Assert.Empty(LoadAlertRules.AumentoBrusco(Semana(0, 11500), anteriores, Opt)); // exatos 15%
    }

    [Fact]
    public void Alerta_MaisKmDeBikeNoMesmoTempo_NaoGeraAlerta()
    {
        var anteriores = new[] { Semana(1, 10000, 60000), Semana(2, 10000, 60000), Semana(3, 10000, 60000) };
        Assert.Empty(LoadAlertRules.AumentoBrusco(Semana(0, 10000, 120000), anteriores, Opt));
    }

    [Fact]
    public void Alerta_CiclismoRespeitaMinimoDeSemanas()
    {
        var anteriores = new[] { Semana(1, 3600), Semana(2, 0), Semana(3, 0) };
        Assert.Empty(LoadAlertRules.AumentoBrusco(Semana(0, 14400), anteriores, Opt));
    }

    [Fact]
    public void Alerta_CorridaContinuaEmDistancia_ENaoSomaComBike()
    {
        var anteriores = new[] { Semana(1, 10000, 0, 30000), Semana(2, 10000, 0, 30000), Semana(3, 10000, 0, 30000) };
        // Mesmo tempo de corrida (1 h), 50% mais km: só a corrida alerta.
        var a = Assert.Single(LoadAlertRules.AumentoBrusco(Semana(0, 10000, 90000, 45000), anteriores, Opt));
        Assert.StartsWith("Volume de corrida", a.Detalhe);
        Assert.Contains("50%", a.Detalhe);
    }

    // ---------- Formatação e seletor ----------

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(2700, "0:45")]
    [InlineData(11400, "3:10")]
    [InlineData(3599, "1:00")] // arredonda ao minuto sem virar "0:60"
    [InlineData(90000, "25:00")]
    public void Horas_EmHoraEMinuto(int segundos, string esperado) => Assert.Equal(esperado, VolumeFormatter.Horas(segundos));

    [Fact]
    public void Seletor_UsaAPedida_OuAPrimeiraComVolume()
    {
        Modalidade[] disponiveis = [Modalidade.Corrida, Modalidade.Ciclismo];
        var soBike = new[] { LoadCalculator.Resumir(Atual, [W(Modalidade.Ciclismo, null, 3600, null, 3600)]) };
        Assert.Equal(Modalidade.Ciclismo, LoadFiltrosVm.Escolher(null, disponiveis, soBike));
        Assert.Equal(Modalidade.Corrida, LoadFiltrosVm.Escolher(Modalidade.Corrida, disponiveis, soBike));
        Assert.Equal(Modalidade.Ciclismo, LoadFiltrosVm.Escolher(Modalidade.Fortalecimento, disponiveis, soBike));
        Assert.Equal(Modalidade.Corrida, LoadFiltrosVm.Escolher(null, disponiveis, [LoadCalculator.Resumir(Atual, [])]));
    }

    // ---------- ResumoSemanaRegras ----------

    private static TreinoNaSemana Corrida(WorkoutStatus s, int plan, int? real = null) =>
        new(TipoTreino.Rodagem, Modalidade.Corrida, s, plan, real, 3000, real is null ? null : 3000);

    private static TreinoNaSemana Bike(WorkoutStatus s, int planSeg, int? realSeg = null, int? realM = null) =>
        new(TipoTreino.Endurance, Modalidade.Ciclismo, s, 50000, realM, planSeg, realSeg);

    [Fact]
    public void Resumo_SeparaPorModalidade_SemSomarKmDeBikeComCorrida()
    {
        var r = ResumoSemanaRegras.Calcular(Atual,
        [
            Bike(WorkoutStatus.Completed, 7200, 6600, 55000),
            Corrida(WorkoutStatus.Completed, 30000, 32000),
            Bike(WorkoutStatus.Partial, 7200, 4800, 40000),
            Corrida(WorkoutStatus.Planned, 10000),
        ]);
        Assert.Equal("3 de 4 treinos", r.TextoTreinos);
        Assert.Equal(40000, r.DistanciaPlanejadaM);
        Assert.Equal(32000, r.DistanciaFeitaM);
        Assert.Equal("Corrida 32/40 km · Ciclismo 3:10/4:00", r.TextoVolume(UnidadeDistancia.Km));
    }

    [Fact]
    public void Resumo_SoCorrida_FicaComoAntes()
    {
        var r = ResumoSemanaRegras.Calcular(Atual, [Corrida(WorkoutStatus.Completed, 40000, 24000)]);
        Assert.Equal("24/40 km", r.TextoVolume(UnidadeDistancia.Km));
    }

    [Fact]
    public void Resumo_SoCiclismo_MostraTempoComONome()
    {
        var r = ResumoSemanaRegras.Calcular(Atual, [Bike(WorkoutStatus.Skipped, 5400, 5400, 40000)]);
        Assert.False(r.TemDistancia);
        Assert.Equal("Ciclismo 0:00/1:30", r.TextoVolume(UnidadeDistancia.Km)); // não realizado não soma no feito
    }

    [Fact]
    public void Resumo_SoFortalecimentoOuVazia_SemVolume()
    {
        Assert.Null(ResumoSemanaRegras.Calcular(Atual, []).TextoVolume(UnidadeDistancia.Km));
        Assert.Null(ResumoSemanaRegras.Calcular(Atual,
            [new(TipoTreino.Core, Modalidade.Fortalecimento, WorkoutStatus.Completed, null, null, 1800, 1800)]).TextoVolume(UnidadeDistancia.Km));
    }
}
