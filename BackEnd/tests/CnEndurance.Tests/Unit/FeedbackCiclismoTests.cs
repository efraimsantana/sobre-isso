using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Feedback;

namespace CnEndurance.Tests.Unit;

/// <summary>Métricas de execução do ciclismo: limites, filtro por modalidade e exibição.</summary>
public class FeedbackCiclismoTests
{
    private static ExecutionInput Input(string chave, decimal valor) => new()
    {
        DuracaoSeg = 3600, Rpe = 5, Sensacao = 4, Metricas = new() { [chave] = valor },
    };

    [Theory]
    [InlineData("potenciaMedia", 0, true)]
    [InlineData("potenciaMedia", 2500, true)]
    [InlineData("potenciaMedia", 2501, false)]
    [InlineData("potenciaNormalizada", 0, true)]
    [InlineData("potenciaNormalizada", 2500, true)]
    [InlineData("potenciaNormalizada", 2501, false)]
    [InlineData("potenciaNormalizada", -1, false)]
    [InlineData("cadenciaMedia", 250, true)]
    [InlineData("cadenciaMedia", 251, false)]
    [InlineData("elevacaoGanhoM", 0, true)]
    [InlineData("elevacaoGanhoM", 10000, true)]
    [InlineData("elevacaoGanhoM", 10001, false)]
    [InlineData("elevacaoGanhoM", -1, false)]
    public void Validar_RespeitaLimites(string chave, int valor, bool valido) =>
        Assert.Equal(!valido, ExecutionService.Validar(Input(chave, valor), Modalidade.Ciclismo).ContainsKey("Metricas." + chave));

    [Fact]
    public void Validar_DistanciaEMetricasSaoOpcionais() =>
        Assert.Empty(ExecutionService.Validar(new ExecutionInput { DuracaoSeg = 3600, Rpe = 5, Sensacao = 4 }, Modalidade.Ciclismo));

    [Fact]
    public void Filtrar_SoGuardaMetricasDaModalidade()
    {
        var valores = new Dictionary<string, decimal> { ["potenciaNormalizada"] = 225, ["elevacaoGanhoM"] = 850, ["inventada"] = 1 };
        Assert.Equal(["potenciaNormalizada", "elevacaoGanhoM"], MetricasModalidade.Filtrar(Modalidade.Ciclismo, valores).Keys);
        Assert.Empty(MetricasModalidade.Filtrar(Modalidade.Corrida, valores));
        Assert.Empty(MetricasModalidade.Filtrar(Modalidade.Fortalecimento, valores));
    }

    [Fact]
    public void ErroLimite_ElevacaoNaUnidadeDoUsuario()
    {
        var def = MetricasModalidade.Para(Modalidade.Ciclismo).Single(m => m.EhElevacao);
        Assert.Equal("Ganho de elevação: entre 0 m e 10.000 m.", FeedbackUi.ErroLimite(def, UnidadeDistancia.Km));
        Assert.Equal("Ganho de elevação: entre 0 ft e 32.808 ft.", FeedbackUi.ErroLimite(def, UnidadeDistancia.Milha));
    }

    [Fact]
    public void ResumoMetricas_SoNoCiclismo()
    {
        var m = new Dictionary<string, decimal> { ["potenciaMedia"] = 210, ["potenciaNormalizada"] = 225, ["cadenciaMedia"] = 88, ["elevacaoGanhoM"] = 850 };
        Assert.Equal("30,0 km/h · 210 W · PN 225 W · 88 rpm · elev. 850 m", FeedbackUi.ResumoMetricas(Modalidade.Ciclismo, 120, m, UnidadeDistancia.Km));
        Assert.Equal("18,6 mph · 210 W · PN 225 W · 88 rpm · elev. 2.789 ft", FeedbackUi.ResumoMetricas(Modalidade.Ciclismo, 120, m, UnidadeDistancia.Milha));
        Assert.Null(FeedbackUi.ResumoMetricas(Modalidade.Ciclismo, null, null, UnidadeDistancia.Km));
        Assert.Null(FeedbackUi.ResumoMetricas(Modalidade.Corrida, 300, null, UnidadeDistancia.Km));
    }

    [Theory]
    [InlineData(Modalidade.Ciclismo, "Velocidade média")]
    [InlineData(Modalidade.Corrida, "Pace médio")]
    public void RotuloRitmo_PorModalidade(Modalidade m, string esperado) => Assert.Equal(esperado, FeedbackUi.RotuloRitmo(m));
}
