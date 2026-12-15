using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Zones;

namespace CnEndurance.Tests.Unit;

public class ZonesValidatorTests
{
    [Fact]
    public void ReferenciasValidas() =>
        Assert.Empty(ZonasValidator.Validar(new ZonasInput(270, 170, 190, 50, MetodoFc.Karvonen, ModeloZonas.Padrao())));

    [Fact]
    public void ReferenciasInvalidas()
    {
        var erros = ZonasValidator.Validar(new ZonasInput(60, 300, 180, 190, MetodoFc.Limiar, null));
        Assert.Contains(erros, e => e.Contains("Pace de limiar"));
        Assert.Contains(erros, e => e.Contains("FC de limiar"));
        Assert.Contains(erros, e => e.Contains("repouso precisa ser menor"));
    }

    [Fact]
    public void Karvonen_PedeMaximaERepouso() =>
        Assert.Contains(ZonasValidator.Validar(new ZonasInput(null, null, 190, null, MetodoFc.Karvonen, null)), e => e.Contains("Karvonen"));

    [Fact]
    public void ModeloInvalido()
    {
        var m = ModeloZonas.Padrao();
        m.Zonas[1].PacePctMin = 140;   // min > max (129)
        m.Zonas[2].Codigo = "Z2";      // repetido
        m.Zonas[3].Nome = "";
        var erros = ZonasValidator.ValidarModelo(m);
        Assert.Contains(erros, e => e.StartsWith("Z2:") && e.Contains("mínimo não pode passar"));
        Assert.Contains(erros, e => e.Contains("código repetido"));
        Assert.Contains(erros, e => e.StartsWith("Z4:") && e.Contains("nome"));
    }

    [Fact]
    public void Form_LePaceNaUnidadeDoUsuario()
    {
        var erros = new List<string>();
        var input = new ZonasForm { PaceLimiar = "7:15" }.ParaInput(UnidadeDistancia.Milha, erros);
        Assert.Empty(erros);
        Assert.Equal(270, input.PaceLimiarSegKm); // 7:15/mi ≈ 4:30/km

        new ZonasForm { PaceLimiar = "4.30" }.ParaInput(UnidadeDistancia.Km, erros);
        Assert.Single(erros);
    }
}
