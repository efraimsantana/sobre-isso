using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Calendar;

namespace CnEndurance.Tests.Unit;

/// <summary>Resumo da semana da tela Hoje do atleta ("3 de 5 treinos · 24/40 km").</summary>
public class ResumoSemanaTests
{
    private static readonly DateOnly Segunda = new(2026, 12, 14);

    private static TreinoNaSemana T(WorkoutStatus status, int? plan = null, int? real = null,
        TipoTreino tipo = TipoTreino.Rodagem, Modalidade mod = Modalidade.Corrida) => new(tipo, mod, status, plan, real);

    [Fact]
    public void ConcluidosSobrePlanejados_EDistanciaFeitaSobrePlanejada()
    {
        var r = ResumoSemanaRegras.Calcular(Segunda,
        [
            T(WorkoutStatus.Completed, 8000, 8200),
            T(WorkoutStatus.Partial, 10000, 6000),
            T(WorkoutStatus.Completed, 6000, 5800),
            T(WorkoutStatus.Skipped, 8000),
            T(WorkoutStatus.Planned, 8000),
        ]);

        Assert.Equal(5, r.Planejados);
        Assert.Equal(3, r.Concluidos); // parcial conta: houve execução
        Assert.Equal(40000, r.DistanciaPlanejadaM);
        Assert.Equal(20000, r.DistanciaFeitaM);
        Assert.Equal(60, r.Percentual);
        Assert.Equal("3 de 5 treinos", r.TextoTreinos);
        Assert.Equal("20/40 km", r.TextoDistancia(UnidadeDistancia.Km));
        Assert.Equal(Segunda.AddDays(6), r.Fim);
    }

    [Fact]
    public void Descanso_NaoContaComoTreino()
    {
        var r = ResumoSemanaRegras.Calcular(Segunda, [T(WorkoutStatus.Planned, tipo: TipoTreino.Descanso), T(WorkoutStatus.Planned, 5000)]);
        Assert.Equal(1, r.Planejados);
        Assert.Equal("0 de 1 treino", r.TextoTreinos);
    }

    [Fact]
    public void Fortalecimento_ContaComoTreino_MasNaoEntraNoVolume()
    {
        var r = ResumoSemanaRegras.Calcular(Segunda,
        [
            T(WorkoutStatus.Completed, plan: 3000, real: 3000, tipo: TipoTreino.Forca, mod: Modalidade.Fortalecimento),
            T(WorkoutStatus.Completed, plan: 5000, real: 5500),
        ]);
        Assert.Equal(2, r.Concluidos);
        Assert.Equal(5000, r.DistanciaPlanejadaM);
        Assert.Equal(5500, r.DistanciaFeitaM);
    }

    [Fact]
    public void ExecucaoSemDistancia_OuNaoRealizado_NaoSomaNoFeito()
    {
        var r = ResumoSemanaRegras.Calcular(Segunda, [T(WorkoutStatus.Completed, 8000, null), T(WorkoutStatus.Skipped, 8000, 4000)]);
        Assert.Equal(0, r.DistanciaFeitaM);
        Assert.Equal(16000, r.DistanciaPlanejadaM);
    }

    [Fact]
    public void SemanaVazia_SemBarra_ESemDistancia()
    {
        var r = ResumoSemanaRegras.Calcular(Segunda, []);
        Assert.True(r.Vazia);
        Assert.Equal(0, r.Percentual);
        Assert.Null(r.TextoDistancia(UnidadeDistancia.Km));
    }

    [Fact]
    public void SoFortalecimento_NaoMostraDistancia()
    {
        var r = ResumoSemanaRegras.Calcular(Segunda, [T(WorkoutStatus.Planned, tipo: TipoTreino.Core, mod: Modalidade.Fortalecimento)]);
        Assert.False(r.Vazia);
        Assert.False(r.TemDistancia);
        Assert.Null(r.TextoDistancia(UnidadeDistancia.Km));
    }

    [Fact]
    public void TreinoExtraAlemDoPlanejado_BarraNaoPassaDe100()
    {
        // Não acontece pela regra (concluído ⊂ planejado), mas a largura da barra fica protegida.
        var r = new ResumoSemana(Segunda, 2, 3, 0, 0);
        Assert.Equal(100, r.Percentual);
    }

    [Fact]
    public void DistanciaEmMilhas()
    {
        var r = ResumoSemanaRegras.Calcular(Segunda, [T(WorkoutStatus.Completed, 16093, 8047)]);
        Assert.Equal("5/10 mi", r.TextoDistancia(UnidadeDistancia.Milha));
    }
}
