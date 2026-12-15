using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Load;

namespace CnEndurance.Tests.Unit;

public class LoadAlertRulesTests
{
    private static readonly LoadAlertOptions Opt = new();
    private static readonly DateOnly Atual = new(2026, 12, 14);

    private static WeeklyLoad Semana(int semanasAtras, int carga, int kmCorrida) =>
        new(Atual.AddDays(-7 * semanasAtras), 3, 3, carga, 0, 0,
            new Dictionary<Modalidade, int>(), new Dictionary<Modalidade, int> { [Modalidade.Corrida] = kmCorrida * 1000 });

    [Fact]
    public void AumentoAcimaDe15PorCento_GeraAlertaDeCargaEVolume()
    {
        var anteriores = new[] { Semana(1, 1000, 30), Semana(2, 1000, 30), Semana(3, 1000, 30) };
        var alertas = LoadAlertRules.AumentoBrusco(Semana(0, 1160, 35), anteriores, Opt);
        Assert.Contains(alertas, a => a.Tipo == LoadAlertTipo.AumentoBruscoCarga && a.Detalhe.Contains("16%"));
        Assert.Contains(alertas, a => a.Tipo == LoadAlertTipo.AumentoBruscoVolume && a.Detalhe.Contains("corrida"));
    }

    [Fact]
    public void AumentoDeExatos15PorCento_NaoGeraAlerta()
    {
        var anteriores = new[] { Semana(1, 1000, 20), Semana(2, 1000, 20), Semana(3, 1000, 20) };
        Assert.Empty(LoadAlertRules.AumentoBrusco(Semana(0, 1150, 23), anteriores, Opt));
    }

    [Fact]
    public void MediaUsaAsTresSemanasAnteriores()
    {
        // média = (600 + 900 + 1200) / 3 = 900 → limite 1035
        var anteriores = new[] { Semana(1, 1200, 0), Semana(2, 900, 0), Semana(3, 600, 0), Semana(4, 5000, 0) };
        Assert.Empty(LoadAlertRules.AumentoBrusco(Semana(0, 1035, 0), anteriores, Opt));
        Assert.Single(LoadAlertRules.AumentoBrusco(Semana(0, 1036, 0), anteriores, Opt));
    }

    [Fact]
    public void SemHistoricoSuficiente_NaoGeraAlerta()
    {
        // Só uma semana-base com treino (mínimo 2): atleta começando não dispara alerta.
        var anteriores = new[] { Semana(1, 300, 10), Semana(2, 0, 0), Semana(3, 0, 0) };
        Assert.Empty(LoadAlertRules.AumentoBrusco(Semana(0, 900, 30), anteriores, Opt));
        // Menos de 3 semanas anteriores disponíveis.
        Assert.Empty(LoadAlertRules.AumentoBrusco(Semana(0, 900, 30), [Semana(1, 300, 10), Semana(2, 300, 10)], Opt));
    }

    [Fact]
    public void LimiarConfiguravel()
    {
        var anteriores = new[] { Semana(1, 1000, 0), Semana(2, 1000, 0), Semana(3, 1000, 0) };
        Assert.Empty(LoadAlertRules.AumentoBrusco(Semana(0, 1100, 0), anteriores, new LoadAlertOptions { PercentualAumento = 10 }));
        Assert.Single(LoadAlertRules.AumentoBrusco(Semana(0, 1101, 0), anteriores, new LoadAlertOptions { PercentualAumento = 10 }));
    }

    private static LoadWorkout W(DateOnly d, WorkoutStatus s) => new(Guid.NewGuid(), d, Modalidade.Corrida, s, null, null, null, null, 0);

    [Fact]
    public void TresSeguidosNaoRealizados_GeraAlerta_ComReferenciaNoPrimeiro()
    {
        var hoje = new DateOnly(2026, 12, 15);
        var treinos = new[]
        {
            W(hoje.AddDays(-6), WorkoutStatus.Completed),
            W(hoje.AddDays(-5), WorkoutStatus.Skipped),
            W(hoje.AddDays(-3), WorkoutStatus.Planned),   // passou sem registro = não realizado
            W(hoje.AddDays(-1), WorkoutStatus.Skipped),
            W(hoje, WorkoutStatus.Planned),               // hoje ainda pode ser feito: ignorado
            W(hoje.AddDays(2), WorkoutStatus.Planned),    // futuro: ignorado
        };
        var a = LoadAlertRules.SequenciaNaoRealizados(treinos, hoje, Opt);
        Assert.NotNull(a);
        Assert.Equal(LoadAlertTipo.SequenciaNaoRealizados, a.Tipo);
        Assert.Equal(hoje.AddDays(-5), a.Referencia);
    }

    [Fact]
    public void SequenciaInterrompidaPorTreinoFeito_NaoGeraAlerta()
    {
        var hoje = new DateOnly(2026, 12, 15);
        var treinos = new[]
        {
            W(hoje.AddDays(-5), WorkoutStatus.Skipped),
            W(hoje.AddDays(-4), WorkoutStatus.Skipped),
            W(hoje.AddDays(-3), WorkoutStatus.Partial),
            W(hoje.AddDays(-1), WorkoutStatus.Skipped),
            W(hoje, WorkoutStatus.Skipped),
        };
        Assert.Null(LoadAlertRules.SequenciaNaoRealizados(treinos, hoje, Opt));
    }

    [Fact]
    public void DorRelatada_DescreveLocalEIntensidade()
    {
        var a = LoadAlertRules.DorRelatada("Longão 18 km", new DateOnly(2026, 12, 13), "Joelho direito", 6);
        Assert.Equal(LoadAlertTipo.DorRelatada, a.Tipo);
        Assert.Contains("Joelho direito", a.Detalhe);
        Assert.Contains("6/10", a.Detalhe);
        Assert.Contains("13/12", a.Detalhe);
    }
}
