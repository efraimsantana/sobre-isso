using System.Text.Json;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Plans;
using CnEndurance.Web.Infrastructure;
using Microsoft.Extensions.Options;

namespace CnEndurance.Tests.Unit;

/// <summary>Ciclismo C1 no catálogo e nos planos (docs/PLANO-CICLISMO.md §3): validação, editor, estimativa e plano rápido.</summary>
public class CiclismoCatalogoTests
{
    private static PassoTreino Passo(AlvoPasso? alvo = null, TipoDuracao dur = TipoDuracao.Tempo, int? valor = 600, int? cadMin = null, int? cadMax = null) =>
        new() { Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = dur, Valor = valor }, Alvo = alvo, CadenciaMin = cadMin, CadenciaMax = cadMax };

    private static AlvoPasso Zona(string z) => new() { Tipo = TipoAlvo.Zona, Valor = z };
    private static AlvoPasso ZonaFc(string z) => new() { Tipo = TipoAlvo.ZonaFc, Valor = z };
    private static AlvoPasso Potencia(int? min, int? max) => new() { Tipo = TipoAlvo.Potencia, Min = min, Max = max };

    private static IReadOnlyList<string> Validar(PassoTreino p, Modalidade m) => EstruturaValidator.Validar(new() { Passos = [p] }, m);

    // ---------- Validação ----------

    [Theory]
    [InlineData("Z6", Modalidade.Ciclismo, true)]
    [InlineData("z6-z7", Modalidade.Ciclismo, true)]
    [InlineData("Z8", Modalidade.Ciclismo, false)]
    [InlineData("Z7-Z6", Modalidade.Ciclismo, false)]
    [InlineData("Z5", Modalidade.Corrida, true)]
    [InlineData("Z6", Modalidade.Corrida, false)]
    [InlineData("Z4-Z6", Modalidade.Corrida, false)]
    public void ZonaValida_PorModalidade(string zona, Modalidade modalidade, bool esperado)
    {
        Assert.Equal(esperado, EstruturaValidator.ZonaValida(zona, modalidade));
        Assert.Equal(esperado, Validar(Passo(Zona(zona)), modalidade).Count == 0);
    }

    [Fact]
    public void ZonaFc_VaiAteZ5_ESoExisteNoCiclismo()
    {
        Assert.Empty(Validar(Passo(ZonaFc("Z1-Z2")), Modalidade.Ciclismo));
        Assert.Contains("zona de FC inválida", Assert.Single(Validar(Passo(ZonaFc("Z6")), Modalidade.Ciclismo)));
        Assert.Contains("só valem em treinos de ciclismo", Assert.Single(Validar(Passo(ZonaFc("Z2")), Modalidade.Corrida)));
    }

    [Theory]
    [InlineData(88, 94, null)]
    [InlineData(30, 200, null)]
    [InlineData(100, 100, null)]
    [InlineData(29, 60, "fora do esperado")]
    [InlineData(150, 201, "fora do esperado")]
    [InlineData(94, 88, "mínimo não pode passar")]
    [InlineData(null, null, "informe a potência")]
    public void Potencia_FaixaEmPercentualDoFtp(int? min, int? max, string? erro)
    {
        var erros = Validar(Passo(Potencia(min, max)), Modalidade.Ciclismo);
        if (erro is null) Assert.Empty(erros);
        else Assert.Contains(erro, Assert.Single(erros));
    }

    [Theory]
    [InlineData(85, 95, null)]
    [InlineData(90, 90, null)]
    [InlineData(95, 85, "mínimo não pode passar")]
    [InlineData(29, 90, "fora do esperado")]
    [InlineData(90, 151, "fora do esperado")]
    public void Cadencia_Faixa(int min, int max, string? erro)
    {
        var erros = Validar(Passo(Zona("Z4"), cadMin: min, cadMax: max), Modalidade.Ciclismo);
        if (erro is null) Assert.Empty(erros);
        else Assert.Contains(erro, Assert.Single(erros));
    }

    [Fact]
    public void AlvosDeOutraModalidade_Recusados()
    {
        var pace = new AlvoPasso { Tipo = TipoAlvo.Pace, Min = 270, Max = 285 };
        Assert.Contains("pace não se aplica ao ciclismo", Assert.Single(Validar(Passo(pace), Modalidade.Ciclismo)));
        Assert.Empty(Validar(Passo(pace), Modalidade.Corrida));
        Assert.Contains("só valem em treinos de ciclismo", Assert.Single(Validar(Passo(Potencia(88, 94)), Modalidade.Corrida)));
        Assert.Contains("cadência", Assert.Single(Validar(Passo(cadMin: 90, cadMax: 90), Modalidade.Corrida)));
        Assert.NotEmpty(Validar(Passo(Potencia(88, 94)), Modalidade.Fortalecimento));
        Assert.Contains("ainda não disponível", Assert.Single(Validar(Passo(new() { Tipo = TipoAlvo.Cadencia, Min = 90 }), Modalidade.Ciclismo)));
    }

    [Fact]
    public void FlagDesligada_TipoDeCiclismoRecusado()
    {
        var soCorrida = new Modalidades(Options.Create(new ModalidadesOptions { Habilitadas = [Modalidade.Corrida] }));
        Assert.All(TiposTreino.NoFormulario(Modalidade.Ciclismo), t => Assert.False(soCorrida.TipoValido(Modalidade.Ciclismo, t)));
        Assert.DoesNotContain(TiposTreino.GruposFormulario(soCorrida.Habilitadas), g => g.Modalidade == Modalidade.Ciclismo);

        var comBike = new Modalidades(Options.Create(new ModalidadesOptions { Habilitadas = [Modalidade.Corrida, Modalidade.Ciclismo] }));
        Assert.True(comBike.TipoValido(Modalidade.Ciclismo, TipoTreino.SweetSpot));
    }

    // ---------- Editor ⇄ domínio ----------

    [Fact]
    public void Mapper_PotenciaCadenciaZonaFcEIndoor_IdaEVolta()
    {
        var form = new TreinoForm
        {
            Nome = "Sweet Spot", Tipo = TipoTreino.SweetSpot, Indoor = true,
            Passos =
            [
                new() { Tipo = TipoPasso.Corrida, DuracaoValor = "10:00", AlvoTipo = TipoAlvo.Potencia, AlvoMin = "88", AlvoMax = "94%", Cadencia = "85-95" },
                new() { Tipo = TipoPasso.Corrida, DuracaoValor = "5:00", AlvoTipo = TipoAlvo.Potencia, AlvoMin = "100", Cadencia = " 90 rpm " },
                new() { Tipo = TipoPasso.Repeticao, Vezes = 2, Passos = [new() { Tipo = TipoPasso.Recuperacao, DuracaoValor = "3:00", AlvoTipo = TipoAlvo.ZonaFc, Zona = "z1 - z2" }] },
            ],
        };
        var erros = new List<string>();
        var e = form.Estrutura(UnidadeDistancia.Km, erros);

        Assert.Empty(erros);
        Assert.True(e.Indoor);
        Assert.Equal((TipoAlvo.Potencia, 88, 94), (e.Passos[0].Alvo!.Tipo, e.Passos[0].Alvo!.Min!.Value, e.Passos[0].Alvo!.Max!.Value));
        Assert.Equal((85, 95), (e.Passos[0].CadenciaMin!.Value, e.Passos[0].CadenciaMax!.Value));
        Assert.Equal((100, 100), (e.Passos[1].Alvo!.Min!.Value, e.Passos[1].Alvo!.Max!.Value));
        Assert.Equal((90, 90), (e.Passos[1].CadenciaMin!.Value, e.Passos[1].CadenciaMax!.Value));
        var fc = e.Passos[2].Passos![0];
        Assert.Equal((TipoAlvo.ZonaFc, "Z1-Z2"), (fc.Alvo!.Tipo, fc.Alvo.Valor));
        Assert.Null(fc.CadenciaMin);
        Assert.Empty(EstruturaValidator.Validar(e, Modalidade.Ciclismo));

        var volta = new TreinoForm();
        volta.PreencherDe(form.Nome, form.Tipo, null, e, UnidadeDistancia.Km);
        Assert.True(volta.Indoor);
        Assert.Equal(("88", "94", "85-95"), (volta.Passos[0].AlvoMin, volta.Passos[0].AlvoMax, volta.Passos[0].Cadencia));
        Assert.Equal(("100", null, "90"), (volta.Passos[1].AlvoMin, volta.Passos[1].AlvoMax, volta.Passos[1].Cadencia));
        Assert.Equal((TipoAlvo.ZonaFc, "Z1-Z2"), (volta.Passos[2].Passos[0].AlvoTipo, volta.Passos[2].Passos[0].Zona));
        Assert.Equal(JsonSerializer.Serialize(e, DomainJson.Options), JsonSerializer.Serialize(volta.Estrutura(UnidadeDistancia.Km, erros), DomainJson.Options));
    }

    [Fact]
    public void Mapper_ErrosDeLeituraComPosicao()
    {
        var form = new List<PassoForm>
        {
            new() { DuracaoValor = "10:00", AlvoTipo = TipoAlvo.Potencia, AlvoMin = "forte", Cadencia = "alta" },
            new() { DuracaoValor = "10:00", AlvoTipo = TipoAlvo.ZonaFc, Zona = "Z6" },
        };
        var erros = new List<string>();
        PassoFormMapper.ParaDominio(form, null, UnidadeDistancia.Km, erros, Modalidade.Ciclismo);
        Assert.Contains(erros, x => x.StartsWith("Passo 1:") && x.Contains("números inteiros na potência"));
        Assert.Contains(erros, x => x.StartsWith("Passo 1:") && x.Contains("cadência inválida"));
        Assert.Contains(erros, x => x.StartsWith("Passo 2:") && x.Contains("Z1 a Z5"));
    }

    [Fact]
    public void Mapper_ForaDoCiclismo_IgnoraIndoorECadencia()
    {
        var form = new TreinoForm { Tipo = TipoTreino.Rodagem, Indoor = true, Passos = [new() { DuracaoValor = "30:00", Cadencia = "90" }] };
        var erros = new List<string>();
        var e = form.Estrutura(UnidadeDistancia.Km, erros);
        Assert.Empty(erros);
        Assert.Null(e.Indoor);
        Assert.Null(e.Passos[0].CadenciaMin);

        form.Tipo = TipoTreino.Endurance;
        form.Indoor = false;
        Assert.Null(form.Estrutura(UnidadeDistancia.Km, erros).Indoor); // desmarcado = não informado
    }

    [Fact]
    public void Editor_TrocarParaCiclismo_PassosIniciaisEOpcoes()
    {
        var form = new TreinoForm { Tipo = TipoTreino.Endurance, Passos = TreinoForm.PassosIniciais() };
        var view = EditorPassos.Processar(form, "Input.Passos", UnidadeDistancia.Km, "/x", "modalidade", null, null, null);

        Assert.Equal([TipoPasso.Aquecimento, TipoPasso.Corrida, TipoPasso.Desaquecimento], form.Passos.Select(p => p.Tipo));
        Assert.Equal(("15:00", "Z1-Z2"), (form.Passos[0].DuracaoValor, form.Passos[0].Zona));
        Assert.Equal((TipoDuracao.Livre, TipoAlvo.Livre), (form.Passos[1].DuracaoTipo, form.Passos[1].AlvoTipo));
        Assert.Equal(("10:00", "Z1"), (form.Passos[2].DuracaoValor, form.Passos[2].Zona));
        Assert.Empty(EstruturaValidator.Validar(form.Estrutura(UnidadeDistancia.Km, []), Modalidade.Ciclismo));

        Assert.True(view.Ciclismo);
        Assert.Equal("Input.Indoor", view.CampoIndoor);
        Assert.DoesNotContain(TipoPasso.Exercicio, view.TiposPasso);
        Assert.Equal(ModalidadeInfo.AlvosPermitidos(Modalidade.Ciclismo), view.Alvos);
        Assert.Equal("Z7", view.OpcoesZona(TipoAlvo.Zona)[^1]);
        Assert.Equal(["Z1", "Z1-Z2", "Z2", "Z2-Z3", "Z3", "Z3-Z4", "Z4", "Z4-Z5", "Z5"], view.OpcoesZona(TipoAlvo.ZonaFc));

        // De volta à corrida sem ter editado: passos da corrida.
        form.Tipo = TipoTreino.Rodagem;
        var corrida = EditorPassos.Processar(form, "Input.Passos", UnidadeDistancia.Km, "/x", "modalidade", null, null, null);
        Assert.Equal("30:00", form.Passos[1].DuracaoValor);
        Assert.Equal("Z5", corrida.OpcoesZona(TipoAlvo.Zona)[^1]);
        Assert.Contains("Z6", corrida.OpcoesZona(TipoAlvo.Zona, "Z6")); // valor atual não some do seletor
        Assert.Contains(TipoPasso.Exercicio, corrida.TiposPasso);
    }

    // ---------- Estimativa ----------

    [Fact]
    public void Estimativa_PorTempo_SemDistancia()
    {
        var e = new EstruturaTreino
        {
            Passos = [Passo(Zona("Z1-Z2"), valor: 900), new() { Tipo = TipoPasso.Repeticao, Vezes = 3, Passos = [Passo(Potencia(88, 94)), Passo(Zona("Z1"), valor: 300)] }],
        };
        Assert.Equal(new Estimativa(null, 900 + 3 * 900, true), WorkoutEstimator.Estimar(e, modalidade: Modalidade.Ciclismo));
    }

    [Theory]
    [InlineData("Z1", 22)]
    [InlineData("Z2", 27)]
    [InlineData("Z3", 30)]
    [InlineData("Z4", 33)]
    [InlineData("Z7", 33)]
    [InlineData("Z1-Z2", 24.5)]
    public void Estimativa_PorDistancia_VelocidadeDaZona(string zona, double kmh)
    {
        foreach (var alvo in new[] { Zona(zona), ZonaFc(zona) })
        {
            var est = WorkoutEstimator.Estimar(new() { Passos = [Passo(alvo, TipoDuracao.Distancia, 10_000)] }, modalidade: Modalidade.Ciclismo);
            Assert.Equal(10_000, est.DistanciaM);
            Assert.Equal((int)Math.Round(10 / kmh * 3600, MidpointRounding.AwayFromZero), est.DuracaoSeg);
        }
    }

    [Theory]
    [InlineData(50, 50, 22)]
    [InlineData(65, 75, 27)]
    [InlineData(88, 94, 33)]  // meio 91% → Z4
    [InlineData(55, 56, 22)]  // meio 55,5%, entre Z1 e Z2
    [InlineData(150, 180, 33)]
    public void Estimativa_Potencia_UsaAZonaDoModelo(int min, int max, double kmh) =>
        Assert.Equal(kmh, WorkoutEstimator.VelocidadeBike(Potencia(min, max), ModeloZonas.PadraoCiclismo()));

    [Fact]
    public void Estimativa_DistanciaMista_EPassoLivre()
    {
        var longo = Passo(null, TipoDuracao.Distancia, 27_000);
        Assert.Equal(new Estimativa(27_000, 3600, true), WorkoutEstimator.Estimar(new() { Passos = [longo] }, modalidade: Modalidade.Ciclismo));
        // Um passo por tempo: a distância total deixa de ser conhecida, a duração soma tudo.
        Assert.Equal(new Estimativa(null, 4200, true), WorkoutEstimator.Estimar(new() { Passos = [longo, Passo()] }, modalidade: Modalidade.Ciclismo));
        Assert.Equal(new Estimativa(null, 3600, false),
            WorkoutEstimator.Estimar(new() { Passos = [longo, Passo(null, TipoDuracao.Livre, null)] }, modalidade: Modalidade.Ciclismo));
    }

    // ---------- Plano rápido ----------

    [Fact]
    public void PlanoRapido_Z7NoCiclismo_ENaoNaCorrida()
    {
        var erros = new List<string>();
        var bike = PlansService.ConteudoAvulso(new() { Tipo = TipoTreino.Sprint, Duracao = "45:00", Zona = "z6-z7" }, UnidadeDistancia.Km, erros);
        Assert.Empty(erros);
        Assert.Equal(Modalidade.Ciclismo, bike.Modalidade);
        var p = Assert.Single(bike.Estrutura.Passos);
        Assert.Equal((TipoPasso.Corrida, TipoAlvo.Zona, "Z6-Z7", 2700), (p.Tipo, p.Alvo!.Tipo, p.Alvo.Valor, p.Duracao!.Valor!.Value));

        PlansService.ConteudoAvulso(new() { Tipo = TipoTreino.Rodagem, Duracao = "45:00", Zona = "Z7" }, UnidadeDistancia.Km, erros);
        Assert.Contains("Zona inválida", Assert.Single(erros));
    }

    // ---------- jsonb ----------

    [Fact]
    public void Json_TreinoAntigoSemOsCampos_Abre()
    {
        var antigo = JsonSerializer.Deserialize<EstruturaTreino>(
            """{"passos":[{"tipo":"corrida","duracao":{"tipo":"tempo","valor":1800},"alvo":{"tipo":"zona","valor":"Z2"}}]}""", DomainJson.Options)!;
        var form = new TreinoForm();
        form.PreencherDe("Rodagem", TipoTreino.Rodagem, null, antigo, UnidadeDistancia.Km);
        Assert.False(form.Indoor);
        Assert.Null(form.Passos[0].Cadencia);
        var json = JsonSerializer.Serialize(form.Estrutura(UnidadeDistancia.Km, []), DomainJson.Options);
        Assert.DoesNotContain("indoor", json);
        Assert.DoesNotContain("cadencia", json);
    }
}
