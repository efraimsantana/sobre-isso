using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Zones;

namespace CnEndurance.Tests.Unit;

public class ZoneResolverTests
{
    private static AthleteZones Zonas(int? paceLimiar = 270, int? fcLimiar = 170, MetodoFc metodo = MetodoFc.Limiar, int? fcMax = null, int? fcRepouso = null) =>
        new() { PaceLimiarSegKm = paceLimiar, FcLimiar = fcLimiar, MetodoFc = metodo, FcMax = fcMax, FcRepouso = fcRepouso };

    [Fact]
    public void Z4_PaceEFcPeloLimiar()
    {
        // Limiar 4:30/km (270 s) → Z4 = 99–105% → 267–284 s; FC limiar 170 → 94–99% → 160–168 bpm
        var z = ZoneResolver.Resolver("Z4", Zonas(), null, UnidadeDistancia.Km)!;
        Assert.Equal(267, z.PaceRapidoSegKm);
        Assert.Equal(284, z.PaceLentoSegKm);
        Assert.Equal(160, z.FcMin);
        Assert.Equal(168, z.FcMax);
        Assert.Equal("Z4 · 4:27–4:44/km · 160–168 bpm", z.Texto);
        Assert.Equal("Limiar", z.Nome);
    }

    [Fact]
    public void Z1_LimiteAberto_MaisLentoQue()
    {
        var z = ZoneResolver.Resolver("Z1", Zonas(), null, UnidadeDistancia.Km)!;
        Assert.Equal(348, z.PaceRapidoSegKm); // 270 × 1,29
        Assert.Null(z.PaceLentoSegKm);
        Assert.Equal("Z1 · > 5:48/km · < 138 bpm", z.Texto);
    }

    [Fact]
    public void Z5_LimiteAberto_MaisRapidoQue()
    {
        var z = ZoneResolver.Resolver("Z5", Zonas(), null, UnidadeDistancia.Km)!;
        Assert.Null(z.PaceRapidoSegKm);
        Assert.Equal(267, z.PaceLentoSegKm);
        Assert.Equal("Z5 · < 4:27/km · ≥ 170 bpm", z.Texto);
    }

    [Fact]
    public void FaixaDeZonas_Z1aZ2()
    {
        var z = ZoneResolver.Resolver("Z1-Z2", Zonas(), null, UnidadeDistancia.Km)!;
        Assert.Equal("Z1-Z2", z.Codigo);
        Assert.Equal(308, z.PaceRapidoSegKm); // 114%
        Assert.Null(z.PaceLentoSegKm);        // Z1 aberto
        Assert.Equal(151, z.FcMax);           // 89%
    }

    [Fact]
    public void PaceNaUnidadeDoUsuario_Milhas()
    {
        var z = ZoneResolver.Resolver("Z4", Zonas(fcLimiar: null), null, UnidadeDistancia.Milha)!;
        Assert.Equal("Z4 · 7:10–7:37/mi", z.Texto);
    }

    [Fact]
    public void SemZonasCadastradas_MostraSoAZona()
    {
        var z = ZoneResolver.Resolver("Z3", null, null, UnidadeDistancia.Km)!;
        Assert.True(z.SemReferencias);
        Assert.Equal("Z3", z.Texto);
    }

    [Fact]
    public void FcPercentualMax()
    {
        var z = ZoneResolver.Resolver("Z2", Zonas(paceLimiar: null, fcLimiar: null, metodo: MetodoFc.PercentualMax, fcMax: 190), null, UnidadeDistancia.Km)!;
        Assert.Equal(114, z.FcMin); // 60%
        Assert.Equal(133, z.FcMax); // 70%
    }

    [Fact]
    public void FcKarvonen()
    {
        // Reserva = 190 − 50 = 140 → Z3 70–80% → 50 + 98 = 148 ; 50 + 112 = 162
        var z = ZoneResolver.Resolver("Z3", Zonas(paceLimiar: null, fcLimiar: null, metodo: MetodoFc.Karvonen, fcMax: 190, fcRepouso: 50), null, UnidadeDistancia.Km)!;
        Assert.Equal(148, z.FcMin);
        Assert.Equal(162, z.FcMax);
    }

    [Fact]
    public void ModeloDoTreinador_ESobrescritaDoAtleta()
    {
        var modeloTreinador = new ModeloZonas { Zonas = [new DefinicaoZona { Codigo = "Z4", Nome = "Limiar T", PacePctMin = 100, PacePctMax = 100 }] };
        Assert.Equal(270, ZoneResolver.Resolver("Z4", Zonas(fcLimiar: null), modeloTreinador, UnidadeDistancia.Km)!.PaceRapidoSegKm);

        var atleta = Zonas(fcLimiar: null);
        atleta.Zonas = new ModeloZonas { Zonas = [new DefinicaoZona { Codigo = "Z4", Nome = "Limiar A", PacePctMin = 110, PacePctMax = 110 }] };
        var z = ZoneResolver.Resolver("Z4", atleta, modeloTreinador, UnidadeDistancia.Km)!;
        Assert.Equal(297, z.PaceRapidoSegKm);
        Assert.Equal("Limiar A", z.Nome);
    }

    [Theory]
    [InlineData("Z9")]
    [InlineData("")]
    [InlineData("Z1-Z2-Z3")]
    public void ZonaInexistente_RetornaNull(string valor) =>
        Assert.Null(ZoneResolver.Resolver(valor, Zonas(), null, UnidadeDistancia.Km));

    [Fact]
    public void Tabela_CincoZonasPadrao() =>
        Assert.Equal(["Z1", "Z2", "Z3", "Z4", "Z5"], ZoneResolver.Tabela(Zonas(), null, UnidadeDistancia.Km).Select(z => z.Codigo));
}
