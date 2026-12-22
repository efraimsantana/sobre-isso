using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Domain.Zones;

namespace CnEndurance.Tests.Unit;

/// <summary>Base do ciclismo (docs/PLANO-CICLISMO.md C1): tipos, zonas Coggan por FTP, alvo por potência ou por zona de FC e unidades.</summary>
public class CiclismoDominioTests
{
    private static AthleteZones Bike(int? ftp = 250, int? fcLimiar = 165) =>
        new() { Modalidade = Modalidade.Ciclismo, FtpWatts = ftp, FcLimiar = fcLimiar, MetodoFc = MetodoFc.Limiar };

    [Theory]
    [InlineData(TipoTreino.Recuperacao)]
    [InlineData(TipoTreino.SweetSpot)]
    [InlineData(TipoTreino.Vo2Max)]
    [InlineData(TipoTreino.ProvaCiclismo)]
    public void TiposDeBike_SaoDoCiclismo(TipoTreino tipo)
    {
        Assert.True(TiposTreino.EhValido(Modalidade.Ciclismo, tipo));
        Assert.False(TiposTreino.EhValido(Modalidade.Corrida, tipo));
        Assert.Equal(Modalidade.Ciclismo, TiposTreino.ModalidadeDe(tipo));
    }

    [Fact]
    public void Ciclismo_DescansoCompartilhado_FortalecimentoPlaceholderSaiu()
    {
        Assert.True(TiposTreino.EhValido(Modalidade.Ciclismo, TipoTreino.Descanso));
        Assert.False(TiposTreino.EhValido(Modalidade.Ciclismo, TipoTreino.Fortalecimento));
        Assert.DoesNotContain(TipoTreino.Descanso, TiposTreino.NoFormulario(Modalidade.Ciclismo));
    }

    [Fact]
    public void Volume_ZonaMaxima_Alvos()
    {
        Assert.Equal(TipoVolume.Tempo, ModalidadeInfo.Volume(Modalidade.Ciclismo));
        Assert.Equal(TipoVolume.Distancia, ModalidadeInfo.Volume(Modalidade.Corrida));
        Assert.Equal(TipoVolume.Nenhum, ModalidadeInfo.Volume(Modalidade.Fortalecimento));
        Assert.Equal(7, ModalidadeInfo.ZonaMaxima(Modalidade.Ciclismo));
        Assert.Equal(5, ModalidadeInfo.ZonaMaxima(Modalidade.Corrida));
        var bike = ModalidadeInfo.AlvosPermitidos(Modalidade.Ciclismo);
        Assert.Contains(TipoAlvo.Potencia, bike);
        Assert.Contains(TipoAlvo.ZonaFc, bike);
        Assert.DoesNotContain(TipoAlvo.Pace, bike);
        Assert.DoesNotContain(TipoAlvo.Potencia, ModalidadeInfo.AlvosPermitidos(Modalidade.Corrida));
    }

    [Fact]
    public void ZonaDePotencia_Z4_EmWatts()
    {
        // FTP 250 → Z4 91–105% → 228–263 W. Base potência: sem bpm no texto.
        var z = ZoneResolver.Resolver("Z4", Bike(), null, UnidadeDistancia.Km, Modalidade.Ciclismo, BaseZona.Potencia)!;
        Assert.Equal(228, z.PotenciaMinW);
        Assert.Equal(263, z.PotenciaMaxW);
        Assert.Equal("Z4 · 228–263 W", z.Texto);
        Assert.Equal("Limiar", z.Nome);
    }

    [Fact]
    public void ZonaDePotencia_Abertas_Z1eZ7()
    {
        Assert.Equal("Z1 · < 138 W", ZoneResolver.Resolver("Z1", Bike(), null, UnidadeDistancia.Km, Modalidade.Ciclismo, BaseZona.Potencia)!.Texto);
        Assert.Equal("Z7 · ≥ 378 W", ZoneResolver.Resolver("Z7", Bike(), null, UnidadeDistancia.Km, Modalidade.Ciclismo, BaseZona.Potencia)!.Texto);
    }

    [Fact]
    public void ZonaDePotencia_SemFtp_MostraPercentual()
    {
        var z = ZoneResolver.Resolver("Z2", Bike(ftp: null, fcLimiar: null), null, UnidadeDistancia.Km, Modalidade.Ciclismo, BaseZona.Potencia)!;
        Assert.Equal("Z2 · 56–75% FTP", z.Texto);
        Assert.True(z.SemFtp);
        Assert.True(z.SemReferencias);
    }

    [Fact]
    public void ZonaDeFc_SoBpm()
    {
        // FC limiar 165 → Z2 69–83% → 114–137 bpm
        var z = ZoneResolver.Resolver("Z2", Bike(), null, UnidadeDistancia.Km, Modalidade.Ciclismo, BaseZona.Fc)!;
        Assert.Equal("Z2 · 114–137 bpm", z.Texto);
    }

    [Fact]
    public void Z6_NaoTemFc_E_NaoExisteNaCorrida()
    {
        var z = ZoneResolver.Resolver("Z6", Bike(), null, UnidadeDistancia.Km, Modalidade.Ciclismo)!;
        Assert.Null(z.FcMin);
        Assert.Null(z.FcMax);
        Assert.Null(ZoneResolver.Resolver("Z6", new AthleteZones { PaceLimiarSegKm = 270 }, null, UnidadeDistancia.Km));
    }

    [Fact]
    public void ModeloEfetivo_CiclismoIgnoraModeloDoTreinador()
    {
        var doTreinador = ModeloZonas.Padrao();
        Assert.Equal(7, ZoneResolver.ModeloEfetivo(null, doTreinador, Modalidade.Ciclismo).Zonas.Count);
        Assert.Same(doTreinador, ZoneResolver.ModeloEfetivo(null, doTreinador, Modalidade.Corrida));
        Assert.Equal(7, ZoneResolver.Tabela(Bike(), doTreinador, UnidadeDistancia.Km, Modalidade.Ciclismo).Count);
    }

    [Fact]
    public void Faixa_Z3aZ4_CombinaPotencia()
    {
        var z = ZoneResolver.Resolver("Z3-Z4", Bike(), null, UnidadeDistancia.Km, Modalidade.Ciclismo, BaseZona.Potencia)!;
        Assert.Equal("Z3-Z4 · 190–263 W", z.Texto);
    }

    [Fact]
    public void UnitFormatter_PotenciaCadenciaElevacao()
    {
        Assert.Equal("235 W", UnitFormatter.FormatarPotencia(235));
        Assert.Equal("220–235 W", UnitFormatter.FormatarFaixaPotencia(235, 220));
        Assert.Equal("88–94% FTP", UnitFormatter.FormatarFaixaPotenciaPct(88, 94));
        Assert.Equal("100% FTP", UnitFormatter.FormatarFaixaPotenciaPct(100, 100));
        Assert.Equal(220, UnitFormatter.WattsDoFtp(250, 88));
        Assert.Equal("85–95 rpm", UnitFormatter.FormatarCadencia(85, 95));
        Assert.Equal("90 rpm", UnitFormatter.FormatarCadencia(90, 90));
        Assert.Equal("850 m", UnitFormatter.FormatarElevacao(850, UnidadeDistancia.Km));
        Assert.Equal("2.789 ft", UnitFormatter.FormatarElevacao(850, UnidadeDistancia.Milha));
    }

    [Theory]
    [InlineData("850", UnidadeDistancia.Km, 850)]
    [InlineData("850 m", UnidadeDistancia.Milha, 850)]
    [InlineData("2789", UnidadeDistancia.Milha, 850)]
    [InlineData("2.789 ft", UnidadeDistancia.Km, 850)]
    [InlineData("850.5", UnidadeDistancia.Km, 851)]
    [InlineData("850,4 m", UnidadeDistancia.Km, 850)]
    public void TryParseElevacao(string texto, UnidadeDistancia unidade, int esperado)
    {
        Assert.True(UnitFormatter.TryParseElevacao(texto, unidade, out var m));
        Assert.Equal(esperado, m);
    }

    [Fact]
    public void TryParseElevacao_Invalido() => Assert.False(UnitFormatter.TryParseElevacao("abc", UnidadeDistancia.Km, out _));
}
