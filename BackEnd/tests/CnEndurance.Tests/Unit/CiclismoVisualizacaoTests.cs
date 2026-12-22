using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure;
using Microsoft.Extensions.Options;

namespace CnEndurance.Tests.Unit;

/// <summary>Ciclismo: exibição da estrutura (potência, zona de FC, cadência, Indoor) e validação/tabela de zonas.</summary>
public class CiclismoVisualizacaoTests
{
    private static AthleteZones Bike(int? ftp = 250, int? fc = 165) => new()
    { Modalidade = Modalidade.Ciclismo, FtpWatts = ftp, FcLimiar = fc, MetodoFc = MetodoFc.Limiar };

    private static PassoTreino Passo(TipoAlvo tipo, string? valor = null, int? min = null, int? max = null, int? cadMin = null, int? cadMax = null) => new()
    {
        Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 600 },
        Alvo = new() { Tipo = tipo, Valor = valor, Min = min, Max = max }, CadenciaMin = cadMin, CadenciaMax = cadMax,
    };

    private static EstruturaView Montar(AthleteZones? zonas, PassoTreino passo, bool? indoor = null, bool paraAtleta = true, ModeloZonas? modelo = null) =>
        WorkoutStructureRenderer.Montar(new EstruturaTreino { Passos = [passo], Indoor = indoor }, zonas, modelo, UnidadeDistancia.Km, paraAtleta, Modalidade.Ciclismo);

    [Fact]
    public void ZonaDePotencia_EmWatts_ComRotuloDePedal_IgnoraModeloDeCorridaDoTreinador()
    {
        var v = Montar(Bike(), Passo(TipoAlvo.Zona, "Z4"), modelo: ModeloZonas.Padrao());
        var p = Assert.Single(v.Passos);
        Assert.Equal("Z4 · 228–263 W", p.Alvo);
        Assert.Equal("cn-zone-z4", p.ZonaCss);
        Assert.Equal("Pedal", p.Rotulo);
        Assert.Equal("bi-bicycle", p.Icone);
        Assert.False(v.AvisoSemFtp || v.AvisoSemFc || v.AvisoSemZonas || v.Indoor);
    }

    [Theory]
    [InlineData("Z6", "Z6 · 303–375 W", "cn-zone-z6")]
    [InlineData("Z7", "Z7 · ≥ 378 W", "cn-zone-z7")]
    public void Z6EZ7_TemCorPropria(string zona, string texto, string css)
    {
        var p = Montar(Bike(), Passo(TipoAlvo.Zona, zona)).Passos[0];
        Assert.Equal(texto, p.Alvo);
        Assert.Equal(css, p.ZonaCss);
    }

    [Fact]
    public void ZonaDeFc_SoBpm_ESemFcNaoSeConfundeComPotencia()
    {
        var com = Montar(Bike(ftp: null), Passo(TipoAlvo.ZonaFc, "Z2"));
        Assert.Equal("Z2 · 114–137 bpm", com.Passos[0].Alvo);
        Assert.Equal("cn-zone-z2", com.Passos[0].ZonaCss);
        Assert.False(com.AvisoSemFtp); // treino só por FC não pede FTP
        Assert.False(com.AvisoSemFc);

        var sem = Montar(Bike(fc: null), Passo(TipoAlvo.ZonaFc, "Z2"));
        Assert.Equal("Z2 · zona de FC", sem.Passos[0].Alvo);
        Assert.True(sem.AvisoSemFc);
    }

    [Fact]
    public void PercentualDoFtp_ComESemFtp()
    {
        var com = Montar(Bike(), Passo(TipoAlvo.Potencia, min: 88, max: 94));
        Assert.Equal("88–94% FTP · 220–235 W", com.Passos[0].Alvo);
        Assert.Null(com.Passos[0].ZonaCss);
        Assert.False(com.AvisoSemFtp);
        Assert.Equal("100% FTP · 250 W", Montar(Bike(), Passo(TipoAlvo.Potencia, min: 100, max: 100)).Passos[0].Alvo);

        var sem = Montar(null, Passo(TipoAlvo.Potencia, min: 88, max: 94));
        Assert.Equal("88–94% FTP", sem.Passos[0].Alvo);
        Assert.True(sem.AvisoSemFtp);
        Assert.False(sem.AvisoSemZonas); // o aviso de pace é só da corrida

        Assert.Equal("Z4 · 91–105% FTP", Montar(null, Passo(TipoAlvo.Zona, "Z4")).Passos[0].Alvo);
        Assert.False(Montar(null, Passo(TipoAlvo.Zona, "Z4"), paraAtleta: false).AvisoSemFtp); // catálogo
    }

    [Fact]
    public void Cadencia_JuntoDoAlvo_OuSozinha()
    {
        Assert.Equal("Z4 · 228–263 W · 85–95 rpm", Montar(Bike(), Passo(TipoAlvo.Zona, "Z4", cadMin: 85, cadMax: 95)).Passos[0].Alvo);
        Assert.Equal("90 rpm", Montar(Bike(), Passo(TipoAlvo.Livre, cadMin: 90, cadMax: 90)).Passos[0].Alvo);
    }

    [Fact]
    public void AvisoDeFtp_TambemParaAlvoDentroDeRepeticao()
    {
        var rep = new PassoTreino { Tipo = TipoPasso.Repeticao, Vezes = 3, Passos = [Passo(TipoAlvo.Zona, "Z5")] };
        Assert.True(Montar(null, rep).AvisoSemFtp);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, false)]
    public void Indoor(bool? valor, bool esperado) =>
        Assert.Equal(esperado, Montar(Bike(), Passo(TipoAlvo.Livre), indoor: valor).Indoor);

    [Theory]
    [InlineData(49, false)]
    [InlineData(50, true)]
    [InlineData(600, true)]
    [InlineData(601, false)]
    public void Validador_FaixaDoFtp(int ftp, bool valido) =>
        Assert.Equal(valido, ZonasValidator.Validar(new ZonasInput(null, 165, null, null, MetodoFc.Limiar, null, ftp), Modalidade.Ciclismo).Count == 0);

    [Fact]
    public void Validador_PaceSoNaCorrida_FtpSoNoCiclismo_ModeloCogganValido()
    {
        Assert.Contains(ZonasValidator.Validar(new ZonasInput(270, null, null, null, MetodoFc.Limiar, null), Modalidade.Ciclismo), e => e.Contains("Pace"));
        Assert.Contains(ZonasValidator.Validar(new ZonasInput(270, null, null, null, MetodoFc.Limiar, null, 250)), e => e.Contains("FTP"));

        var modelo = ModeloZonas.PadraoCiclismo();
        Assert.Empty(ZonasValidator.ValidarModelo(modelo));
        modelo.Zonas[3].PotenciaPctMin = 110; // acima do máximo (105)
        Assert.Contains(ZonasValidator.ValidarModelo(modelo), e => e.StartsWith("Z4:") && e.Contains("potência"));
    }

    [Fact]
    public void Tabela_SeteZonas_ComPercentualWattsEBpm()
    {
        var t = TabelaZonasView.Montar(Bike(), ModeloZonas.Padrao(), UnidadeDistancia.Km, modalidade: Modalidade.Ciclismo);
        Assert.Equal(7, t.Linhas.Count);
        var z4 = t.Linhas[3];
        Assert.Equal(("228–263 W", "91–105% FTP", "157–173 bpm"), (z4.Potencia, z4.PotenciaPct, z4.Fc));
        Assert.Equal("–", t.Linhas[6].Fc);
        Assert.False(t.SemReferencias);
        Assert.True(TabelaZonasView.Montar(null, null, UnidadeDistancia.Km, modalidade: Modalidade.Ciclismo).SemReferencias);
        Assert.Equal(7, ZonasForm.De(null, ModeloZonas.Padrao(), UnidadeDistancia.Km, Modalidade.Ciclismo).Zonas.Count);
    }

    [Fact]
    public void Abas_SoModalidadesHabilitadasComZonas()
    {
        static IModalidades M(params Modalidade[] m) => new Modalidades(Options.Create(new ModalidadesOptions { Habilitadas = [.. m] }));
        var todas = M(Modalidade.Corrida, Modalidade.Fortalecimento, Modalidade.Ciclismo);
        Assert.Equal([Modalidade.Corrida, Modalidade.Ciclismo], ZonasModalidade.Disponiveis(todas));
        Assert.Equal(Modalidade.Corrida, ZonasModalidade.DaUrl(null, todas));
        Assert.Equal(Modalidade.Ciclismo, ZonasModalidade.DaUrl("ciclismo", todas));
        Assert.Null(ZonasModalidade.DaUrl("fortalecimento", todas));
        Assert.Null(ZonasModalidade.DaUrl("ciclismo", M(Modalidade.Corrida)));
    }
}
