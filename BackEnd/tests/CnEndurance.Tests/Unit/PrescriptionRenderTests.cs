using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Prescription;

namespace CnEndurance.Tests.Unit;

/// <summary>Renderização da estrutura para um atleta (zona → pace/FC, unidade de quem vê).</summary>
public class PrescriptionRenderTests
{
    private static readonly EstruturaTreino Treino = new()
    {
        Passos =
        [
            new() { Tipo = TipoPasso.Aquecimento, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 900 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z1-Z2" } },
            new()
            {
                Tipo = TipoPasso.Repeticao, Vezes = 6,
                Passos =
                [
                    new() { Tipo = TipoPasso.Tiro, Duracao = new() { Tipo = TipoDuracao.Distancia, Valor = 800 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z4" } },
                    new() { Tipo = TipoPasso.Recuperacao, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 120 }, Alvo = new() { Tipo = TipoAlvo.Livre } },
                ],
            },
            new() { Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = TipoDuracao.Distancia, Valor = 2000 }, Alvo = new() { Tipo = TipoAlvo.Pace, Min = 240, Max = 250 } },
        ],
        Observacoes = "Cadência alta nos tiros.",
    };

    [Fact]
    public void ZonaConvertidaComAsReferenciasDoAtleta()
    {
        var zonas = new AthleteZones { PaceLimiarSegKm = 270, FcLimiar = 170, MetodoFc = MetodoFc.Limiar };
        var v = WorkoutStructureRenderer.Montar(Treino, zonas, null, UnidadeDistancia.Km);

        var tiro = v.Passos[1].Filhos[0];
        Assert.Equal("6×", v.Passos[1].Rotulo);
        Assert.Equal(6, v.Passos[1].Vezes);
        Assert.Equal("800 m", tiro.Duracao);
        Assert.Equal("Z4 · 4:27–4:44/km · 160–168 bpm", tiro.Alvo);
        Assert.Equal("cn-zone-z4", tiro.ZonaCss);
        Assert.Null(v.Passos[1].Filhos[1].Alvo);         // livre
        Assert.Equal("15:00", v.Passos[0].Duracao);
        Assert.Equal("cn-zone-z1", v.Passos[0].ZonaCss);
        Assert.Equal("4:00–4:10/km", v.Passos[2].Alvo);  // pace fixo
        Assert.Equal("2,0 km", v.Passos[2].Duracao);
        Assert.False(v.AvisoSemZonas);
        Assert.NotNull(v.Estimativa.DistanciaM);
    }

    [Fact]
    public void UnidadeDeQuemVe_Milhas()
    {
        var zonas = new AthleteZones { PaceLimiarSegKm = 270 };
        var v = WorkoutStructureRenderer.Montar(Treino, zonas, null, UnidadeDistancia.Milha);
        Assert.Equal("Z4 · 7:10–7:37/mi", v.Passos[1].Filhos[0].Alvo);
        Assert.Equal("6:26–6:42/mi", v.Passos[2].Alvo);
        Assert.Equal("800 m", v.Passos[1].Filhos[0].Duracao); // pista continua em metros
        Assert.Equal("1,24 mi", v.Passos[2].Duracao);
    }

    [Fact]
    public void AtletaSemZonas_MostraSoAZonaEAviso()
    {
        var v = WorkoutStructureRenderer.Montar(Treino, null, null, UnidadeDistancia.Km);
        Assert.Equal("Z4", v.Passos[1].Filhos[0].Alvo);
        Assert.True(v.AvisoSemZonas);

        var catalogo = WorkoutStructureRenderer.Montar(Treino, null, null, UnidadeDistancia.Km, paraAtleta: false);
        Assert.False(catalogo.AvisoSemZonas);
    }

    [Fact]
    public void ModeloDoTreinador_UsadoQuandoAtletaNaoTemSobrescrita()
    {
        var modelo = ModeloZonas.Padrao();
        modelo.Zonas[3].PacePctMin = 100;
        modelo.Zonas[3].PacePctMax = 100;
        var v = WorkoutStructureRenderer.Montar(Treino, new AthleteZones { PaceLimiarSegKm = 270 }, modelo, UnidadeDistancia.Km);
        Assert.Equal("Z4 · 4:30–4:30/km", v.Passos[1].Filhos[0].Alvo);
    }

    [Fact]
    public void AlvosFcERpe()
    {
        Assert.Equal("150–160 bpm", WorkoutStructureRenderer.TextoAlvo(new() { Tipo = TipoAlvo.Fc, Min = 150, Max = 160 }, null, null, UnidadeDistancia.Km));
        Assert.Equal("RPE 7", WorkoutStructureRenderer.TextoAlvo(new() { Tipo = TipoAlvo.Rpe, Min = 7, Max = 7 }, null, null, UnidadeDistancia.Km));
    }
}
