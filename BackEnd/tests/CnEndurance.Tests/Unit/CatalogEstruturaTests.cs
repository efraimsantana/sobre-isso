using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;

namespace CnEndurance.Tests.Unit;

/// <summary>Estimativa de distância/duração, validação da estrutura e editor de passos (feature Catalog).</summary>
public class CatalogEstruturaTests
{
    private static PassoTreino Passo(TipoPasso tipo, TipoDuracao dur, int? valor, AlvoPasso? alvo = null) =>
        new() { Tipo = tipo, Duracao = new() { Tipo = dur, Valor = valor }, Alvo = alvo };

    private static AlvoPasso Pace(int min, int max) => new() { Tipo = TipoAlvo.Pace, Min = min, Max = max };
    private static AlvoPasso Zona(string z) => new() { Tipo = TipoAlvo.Zona, Valor = z };

    // ---------- Estimativa ----------

    [Fact]
    public void Estimativa_SomaTempoDistanciaERepeticoes()
    {
        var e = new EstruturaTreino
        {
            Passos =
            [
                Passo(TipoPasso.Aquecimento, TipoDuracao.Distancia, 1000, Pace(300, 300)), // 1000 m, 300 s
                Passo(TipoPasso.Corrida, TipoDuracao.Tempo, 600, Pace(290, 310)),          // 600 s a 300 s/km = 2000 m
                new()
                {
                    Tipo = TipoPasso.Repeticao, Vezes = 3,
                    Passos =
                    [
                        Passo(TipoPasso.Tiro, TipoDuracao.Distancia, 400, Pace(240, 240)), // 400 m, 96 s
                        Passo(TipoPasso.Descanso, TipoDuracao.Tempo, 60),                 // parado: 0 m, 60 s
                    ],
                },
            ],
        };

        var est = WorkoutEstimator.Estimar(e);

        Assert.Equal(4200, est.DistanciaM);
        Assert.Equal(300 + 600 + 3 * (96 + 60), est.DuracaoSeg);
        Assert.True(est.Completa);
    }

    [Fact]
    public void Estimativa_PassoLivre_MarcaIncompleta()
    {
        var e = new EstruturaTreino { Passos = [Passo(TipoPasso.Corrida, TipoDuracao.Tempo, 600, Pace(300, 300)), Passo(TipoPasso.Corrida, TipoDuracao.Livre, null)] };
        var est = WorkoutEstimator.Estimar(e);
        Assert.Equal(2000, est.DistanciaM);
        Assert.False(est.Completa);
        Assert.EndsWith("+ livre", est.Texto(UnidadeDistancia.Km));
    }

    [Fact]
    public void Estimativa_Zona_UsaReferenciaDoAtletaOuPadrao()
    {
        var e = new EstruturaTreino { Passos = [Passo(TipoPasso.Corrida, TipoDuracao.Distancia, 1000, Zona("Z4"))] };

        // Sem atleta (catálogo): limiar de referência 5:00/km → Z4 = 297–315 s/km → média 306.
        Assert.Equal(306, WorkoutEstimator.Estimar(e).DuracaoSeg);

        // Atleta com limiar 4:30 → Z4 = 267–284 → 275,5 → 276 s.
        var zonas = new AthleteZones { PaceLimiarSegKm = 270 };
        Assert.Equal(276, WorkoutEstimator.Estimar(e, zonas).DuracaoSeg);
    }

    [Fact]
    public void Estimativa_Texto_NaUnidadeDoUsuario()
    {
        var est = new Estimativa(8000, 2700, true);
        Assert.Equal("≈ 8,0 km · 45:00", est.Texto(UnidadeDistancia.Km));
        Assert.Equal("≈ 4,97 mi · 45:00", est.Texto(UnidadeDistancia.Milha));
        Assert.Null(Estimativa.Vazia.Texto(UnidadeDistancia.Km));
    }

    // ---------- Validação ----------

    [Fact]
    public void Validacao_EstruturaValida_SemErros()
    {
        var e = new EstruturaTreino
        {
            Passos =
            [
                Passo(TipoPasso.Aquecimento, TipoDuracao.Tempo, 900, Zona("Z1-Z2")),
                new()
                {
                    Tipo = TipoPasso.Repeticao, Vezes = 3,
                    Passos = [new() { Tipo = TipoPasso.Repeticao, Vezes = 4, Passos = [Passo(TipoPasso.Tiro, TipoDuracao.Distancia, 400, Zona("Z5"))] }],
                },
                Passo(TipoPasso.Desaquecimento, TipoDuracao.Livre, null, new() { Tipo = TipoAlvo.Rpe, Min = 2, Max = 3 }),
            ],
        };
        Assert.Empty(EstruturaValidator.Validar(e));
    }

    [Fact]
    public void Validacao_ApontaErrosComPosicao()
    {
        var e = new EstruturaTreino
        {
            Passos =
            [
                new() { Tipo = TipoPasso.Repeticao, Vezes = 0, Passos = [] },
                new()
                {
                    Tipo = TipoPasso.Repeticao, Vezes = 2,
                    Passos =
                    [
                        Passo(TipoPasso.Tiro, TipoDuracao.Distancia, 0, Zona("Z9-Z1")),
                        new() { Tipo = TipoPasso.Repeticao, Vezes = 2, Passos = [new() { Tipo = TipoPasso.Repeticao, Vezes = 2, Passos = [Passo(TipoPasso.Tiro, TipoDuracao.Tempo, 30)] }] },
                    ],
                },
                Passo(TipoPasso.Corrida, TipoDuracao.Tempo, 600, Pace(320, 280)),
                Passo(TipoPasso.Corrida, TipoDuracao.Tempo, 600, new() { Tipo = TipoAlvo.Fc }),
            ],
        };
        var erros = EstruturaValidator.Validar(e);
        Assert.Contains(erros, x => x.StartsWith("Passo 1:") && x.Contains("quantas vezes"));
        Assert.Contains(erros, x => x.StartsWith("Passo 1:") && x.Contains("pelo menos um passo"));
        Assert.Contains(erros, x => x.StartsWith("Passo 2.1:") && x.Contains("distância"));
        Assert.Contains(erros, x => x.StartsWith("Passo 2.1:") && x.Contains("zona inválida"));
        Assert.Contains(erros, x => x.StartsWith("Passo 2.2.1:") && x.Contains("níveis de repetição"));
        Assert.Contains(erros, x => x.StartsWith("Passo 3:") && x.Contains("mínimo não pode passar"));
        Assert.Contains(erros, x => x.StartsWith("Passo 4:") && x.Contains("informe o FC"));
    }

    [Theory]
    [InlineData("Z4", true)]
    [InlineData("z1-z2", true)]
    [InlineData("Z2-Z1", false)]
    [InlineData("Z0", false)]
    [InlineData("Z4-Z4", false)]
    [InlineData("", false)]
    public void ZonaValida(string valor, bool esperado) => Assert.Equal(esperado, EstruturaValidator.ZonaValida(valor));

    // ---------- Editor (form ⇄ domínio) ----------

    [Fact]
    public void Editor_LeValoresNaUnidadeDoTreinador_Milhas()
    {
        var form = new List<PassoForm>
        {
            new() { Tipo = TipoPasso.Corrida, DuracaoTipo = TipoDuracao.Distancia, DuracaoValor = "1", AlvoTipo = TipoAlvo.Pace, AlvoMin = "6:40", AlvoMax = "6:26" },
            new() { Tipo = TipoPasso.Tiro, DuracaoTipo = TipoDuracao.Distancia, DuracaoValor = "800 m", AlvoTipo = TipoAlvo.Zona, Zona = "z5" },
        };
        var erros = new List<string>();
        var e = PassoFormMapper.ParaDominio(form, " Cadência alta ", UnidadeDistancia.Milha, erros);

        Assert.Empty(erros);
        Assert.Equal(1609, e.Passos[0].Duracao!.Valor);          // 1 mi
        Assert.Equal(240, e.Passos[0].Alvo!.Min);                  // 6:26/mi ≈ 4:00/km (lado rápido em Min)
        Assert.Equal(249, e.Passos[0].Alvo!.Max);                  // 6:40/mi ≈ 4:09/km
        Assert.Equal(800, e.Passos[1].Duracao!.Valor);            // metros de pista continuam metros
        Assert.Equal("Z5", e.Passos[1].Alvo!.Valor);
        Assert.Equal("Cadência alta", e.Observacoes);

        // Volta para o formulário na unidade do treinador.
        var volta = PassoFormMapper.ParaForm(e, UnidadeDistancia.Milha);
        Assert.Equal("1,00 mi", volta[0].DuracaoValor);
        Assert.Equal("6:26", volta[0].AlvoMin);
        Assert.Equal("800 m", volta[1].DuracaoValor);
    }

    [Fact]
    public void Editor_ErrosDeLeitura_IndicamOPasso()
    {
        var form = new List<PassoForm>
        {
            new() { Tipo = TipoPasso.Repeticao, Vezes = 2, Passos = [new() { Tipo = TipoPasso.Tiro, DuracaoTipo = TipoDuracao.Tempo, DuracaoValor = "abc", AlvoTipo = TipoAlvo.Pace, AlvoMin = "4.30" }] },
        };
        var erros = new List<string>();
        PassoFormMapper.ParaDominio(form, null, UnidadeDistancia.Km, erros);
        Assert.Contains(erros, x => x.StartsWith("Passo 1.1:") && x.Contains("tempo inválido"));
        Assert.Contains(erros, x => x.StartsWith("Passo 1.1:") && x.Contains("pace inválido"));
    }

    [Fact]
    public void Editor_Operacoes_AdicionarRemoverMover()
    {
        var passos = new List<PassoForm>();
        PassoFormMapper.Aplicar(passos, "adicionar", null, TipoPasso.Aquecimento);
        PassoFormMapper.Aplicar(passos, "adicionar", null, TipoPasso.Repeticao);
        Assert.Equal([TipoPasso.Aquecimento, TipoPasso.Repeticao], passos.Select(p => p.Tipo));
        Assert.Equal(2, passos[1].Passos.Count); // tiro + recuperação

        PassoFormMapper.Aplicar(passos, "adicionar", "1", TipoPasso.Repeticao);      // repetição aninhada (nível 2)
        PassoFormMapper.Aplicar(passos, "adicionar", "1.2", TipoPasso.Repeticao);    // nível 3: ignorado
        Assert.Equal(TipoPasso.Repeticao, passos[1].Passos[2].Tipo);
        Assert.Equal(2, passos[1].Passos[2].Passos.Count);

        PassoFormMapper.Aplicar(passos, "remover", "1.0", null);
        Assert.Equal(TipoPasso.Recuperacao, passos[1].Passos[0].Tipo);

        PassoFormMapper.Aplicar(passos, "subir", "1", null);
        Assert.Equal(TipoPasso.Repeticao, passos[0].Tipo);
        PassoFormMapper.Aplicar(passos, "descer", "0", null);
        Assert.Equal(TipoPasso.Aquecimento, passos[0].Tipo);

        PassoFormMapper.Aplicar(passos, "remover", "9.9", null); // caminho inválido: nada acontece
        Assert.Equal(2, passos.Count);
    }

    [Fact]
    public void Tags_Normalizadas()
    {
        Assert.Equal(["pista", "vo2", "base"], CatalogService.LerTags("Pista, #VO2;base  pista"));
    }
}
