using System.Text.Json;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Load;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure;
using Microsoft.Extensions.Options;

namespace CnEndurance.Tests.Unit;

/// <summary>Modalidade Fortalecimento, fase F1 (docs/PLANO-FORTALECIMENTO.md): tipos, exercício, validação, estimativa e carga.</summary>
public class FortalecimentoTests
{
    private static ExercicioPrescrito Agachamento() => new()
    {
        Nome = "Agachamento livre",
        Series = 4,
        RepeticoesMin = 8,
        RepeticoesMax = 10,
        Carga = new() { Tipo = TipoCarga.Kg, Min = 60, Max = 60 },
        DescansoSeg = 90,
    };

    private static PassoTreino Exercicio(ExercicioPrescrito e) => new() { Tipo = TipoPasso.Exercicio, Exercicio = e };

    // ---------- Tipos e modalidade ----------

    [Theory]
    [InlineData(TipoTreino.Forca)]
    [InlineData(TipoTreino.Hipertrofia)]
    [InlineData(TipoTreino.ResistenciaMuscular)]
    [InlineData(TipoTreino.Potencia)]
    [InlineData(TipoTreino.Core)]
    [InlineData(TipoTreino.Mobilidade)]
    [InlineData(TipoTreino.Funcional)]
    [InlineData(TipoTreino.Prevencao)]
    public void TiposDeForca_SoValemEmFortalecimento(TipoTreino tipo)
    {
        Assert.True(TiposTreino.EhValido(Modalidade.Fortalecimento, tipo));
        Assert.False(TiposTreino.EhValido(Modalidade.Corrida, tipo));
        Assert.Equal(Modalidade.Fortalecimento, TiposTreino.ModalidadeDe(tipo));
        Assert.StartsWith("#", TiposTreino.Cor(tipo));
        Assert.NotEqual("#525252", TiposTreino.Cor(tipo));
    }

    [Theory]
    [InlineData(TipoTreino.Rodagem)]
    [InlineData(TipoTreino.Fortalecimento)]
    [InlineData(TipoTreino.Descanso)]
    public void TiposDeCorrida_ContinuamEmCorrida(TipoTreino tipo) =>
        Assert.Equal(Modalidade.Corrida, TiposTreino.ModalidadeDe(tipo));

    [Fact]
    public void CoresDeForca_NaoRepetemAsDaCorrida()
    {
        var corrida = TiposTreino.PorModalidade[Modalidade.Corrida].Where(t => t != TipoTreino.Descanso).Select(TiposTreino.Cor).ToHashSet();
        var forca = TiposTreino.NoFormulario(Modalidade.Fortalecimento).Where(t => !TiposTreino.EhCompartilhado(t)).Select(TiposTreino.Cor).ToList();
        Assert.Equal(8, forca.Count);
        Assert.Equal(forca.Count, forca.Distinct().Count());
        Assert.DoesNotContain(forca, corrida.Contains);
    }

    [Fact]
    public void GruposFormulario_DescansoEmTodosOsGrupos()
    {
        var grupos = TiposTreino.GruposFormulario([Modalidade.Corrida, Modalidade.Fortalecimento]);
        Assert.Equal([Modalidade.Corrida, Modalidade.Fortalecimento], grupos.Select(g => g.Modalidade));
        Assert.Contains(TipoTreino.Descanso, grupos[0].Tipos);
        Assert.Equal(TipoTreino.Descanso, grupos[1].Tipos[^1]);
        Assert.Equal("Força", TiposTreino.Rotulo(grupos[1].Tipos[0]));
    }

    [Fact]
    public void FlagDesligada_TipoDeForcaNaoEValido()
    {
        var soCorrida = new Modalidades(Options.Create(new ModalidadesOptions { Habilitadas = [Modalidade.Corrida] }));
        Assert.False(soCorrida.TipoValido(Modalidade.Fortalecimento, TipoTreino.Forca));

        var comForca = new Modalidades(Options.Create(new ModalidadesOptions { Habilitadas = [Modalidade.Corrida, Modalidade.Fortalecimento] }));
        Assert.True(comForca.TipoValido(Modalidade.Fortalecimento, TipoTreino.Forca));
    }

    // ---------- Formatação (kg para todos) ----------

    [Fact]
    public void FormatarExercicio_LinhaDePlanilha()
    {
        Assert.Equal("4 × 8–10 · 60 kg · desc. 1:30", UnitFormatter.FormatarExercicio(Agachamento()));
        Assert.Equal("3 × 45 s cada lado · peso corporal",
            UnitFormatter.FormatarExercicio(new() { Nome = "Prancha lateral", Series = 3, TempoSeg = 45, PorLado = true, Carga = new() { Tipo = TipoCarga.PesoCorporal } }));
        Assert.Equal("5 × 3 · 80–85% RM · desc. 3:00 · cadência 3-1-1-0",
            UnitFormatter.FormatarExercicio(new() { Nome = "Terra", Series = 5, RepeticoesMin = 3, RepeticoesMax = 3, Carga = new() { Tipo = TipoCarga.PercentualRm, Min = 80, Max = 85 }, DescansoSeg = 180, Cadencia = "3-1-1-0" }));
    }

    [Theory]
    [InlineData(TipoCarga.Kg, 62.5, 62.5, "62,5 kg")]
    [InlineData(TipoCarga.Kg, 60, 70, "60–70 kg")]
    [InlineData(TipoCarga.Rpe, 8, 8, "RPE 8")]
    [InlineData(TipoCarga.Rir, 2, 2, "RIR 2")]
    public void FormatarCarga(TipoCarga tipo, double min, double max, string esperado) =>
        Assert.Equal(esperado, UnitFormatter.FormatarCarga(new() { Tipo = tipo, Min = (decimal)min, Max = (decimal)max }));

    [Fact]
    public void FormatarCarga_LivreENula() =>
        Assert.Null(UnitFormatter.FormatarCarga(new() { Tipo = TipoCarga.Livre }) ?? UnitFormatter.FormatarCarga(null));

    [Theory]
    [InlineData("10", 10, 10)]
    [InlineData("8-12", 8, 12)]
    [InlineData("8–12", 8, 12)]
    [InlineData("12 - 8", 8, 12)]
    [InlineData("8 a 12", 8, 12)]
    public void TryParseRepeticoes(string texto, int min, int max)
    {
        Assert.True(UnitFormatter.TryParseRepeticoes(texto, out var a, out var b));
        Assert.Equal((min, max), (a, b));
    }

    [Theory]
    [InlineData("45", 45)]
    [InlineData("45s", 45)]
    [InlineData("1:30", 90)]
    [InlineData("2min", 120)]
    public void TryParseTempoCurto(string texto, int seg)
    {
        Assert.True(UnitFormatter.TryParseTempoCurto(texto, out var s));
        Assert.Equal(seg, s);
    }

    [Theory]
    [InlineData("62,5", 62.5)]
    [InlineData("62.5 kg", 62.5)]
    [InlineData("75%", 75)]
    public void TryParseValorCarga(string texto, double esperado)
    {
        Assert.True(UnitFormatter.TryParseValorCarga(texto, out var v));
        Assert.Equal((decimal)esperado, v);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("")]
    public void TryParseValorCarga_Invalido(string texto) => Assert.False(UnitFormatter.TryParseValorCarga(texto, out _));

    // ---------- Validação ----------

    [Fact]
    public void Validar_ExercicioCompletoECircuito_SemErros()
    {
        var e = new EstruturaTreino
        {
            Passos =
            [
                new() { Tipo = TipoPasso.Aquecimento, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 600 } },
                Exercicio(Agachamento()),
                new()
                {
                    Tipo = TipoPasso.Repeticao, Vezes = 3,
                    Passos =
                    [
                        Exercicio(new() { Nome = "Prancha", Series = 1, TempoSeg = 45 }),
                        Exercicio(new() { Nome = "Ponte de glúteo", Series = 1, RepeticoesMin = 15, RepeticoesMax = 15, Carga = new() { Tipo = TipoCarga.PesoCorporal } }),
                    ],
                },
            ],
        };
        Assert.Empty(EstruturaValidator.Validar(e, Modalidade.Fortalecimento));
    }

    [Fact]
    public void Validar_ExercicioInvalido_ApontaCadaProblema()
    {
        var e = new EstruturaTreino
        {
            Passos =
            [
                Exercicio(new() { Nome = "", Series = 0, RepeticoesMin = 10, RepeticoesMax = 10, TempoSeg = 30, Carga = new() { Tipo = TipoCarga.Kg, Min = 600 }, DescansoSeg = 1200 }),
            ],
        };
        var erros = EstruturaValidator.Validar(e, Modalidade.Fortalecimento);
        Assert.Contains(erros, x => x.Contains("nome do exercício"));
        Assert.Contains(erros, x => x.Contains("séries de 1 a 20"));
        Assert.Contains(erros, x => x.Contains("repetições ou tempo"));
        Assert.Contains(erros, x => x.Contains("carga em kg fora do esperado"));
        Assert.Contains(erros, x => x.Contains("descanso"));
        Assert.All(erros, x => Assert.StartsWith("Passo 1:", x));
    }

    [Fact]
    public void Validar_Fortalecimento_SemZonaPaceNemDistancia()
    {
        var e = new EstruturaTreino
        {
            Passos =
            [
                new() { Tipo = TipoPasso.Aquecimento, Duracao = new() { Tipo = TipoDuracao.Distancia, Valor = 1000 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z2" } },
                new() { Tipo = TipoPasso.Exercicio, Duracao = new() { Tipo = TipoDuracao.Livre } },
            ],
        };
        var erros = EstruturaValidator.Validar(e, Modalidade.Fortalecimento);
        Assert.Contains("Passo 1: distância não se aplica a fortalecimento.", erros);
        Assert.Contains("Passo 1: zona, pace e FC não se aplicam a fortalecimento.", erros);
        Assert.Contains("Passo 2: informe o exercício.", erros);
    }

    [Fact]
    public void Validar_Corrida_NaoAceitaDetalheDeExercicio_MasAceitaExercicioSimples()
    {
        var comDetalhe = new EstruturaTreino { Passos = [Exercicio(Agachamento())] };
        Assert.Contains("Passo 1: séries e carga só valem em treinos de fortalecimento.", EstruturaValidator.Validar(comDetalhe));

        // Fortalecimento "rápido" na planilha de corrida (educativos): passo Exercício só com tempo, como antes.
        var simples = new EstruturaTreino { Passos = [new() { Tipo = TipoPasso.Exercicio, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 600 } }] };
        Assert.Empty(EstruturaValidator.Validar(simples));
    }

    // ---------- Editor ⇄ domínio ----------

    [Fact]
    public void Mapper_FormParaDominioEDeVolta()
    {
        var form = new List<PassoForm>
        {
            new()
            {
                Tipo = TipoPasso.Exercicio, ExNome = " Agachamento livre ", ExSeries = "4", ExVolume = "8-10",
                CargaTipo = TipoCarga.Kg, CargaMin = "62,5", ExDescanso = "1:30", ExPorLado = false,
            },
            new() { Tipo = TipoPasso.Repeticao, Vezes = 3, Passos = [new() { Tipo = TipoPasso.Exercicio, ExNome = "Prancha", ExSeries = "1", ExMedida = MedidaExercicio.Tempo, ExVolume = "45" }] },
        };
        var erros = new List<string>();
        var estrutura = PassoFormMapper.ParaDominio(form, null, UnidadeDistancia.Milha, erros, Modalidade.Fortalecimento);

        Assert.Empty(erros);
        var ag = estrutura.Passos[0].Exercicio!;
        Assert.Equal("Agachamento livre", ag.Nome);
        Assert.Equal((4, 8, 10, 90), (ag.Series, ag.RepeticoesMin!.Value, ag.RepeticoesMax!.Value, ag.DescansoSeg!.Value));
        Assert.Equal(TipoCarga.Kg, ag.Carga!.Tipo);
        Assert.Equal(62.5m, ag.Carga.Min); // kg mesmo para quem usa milhas
        Assert.Null(estrutura.Passos[0].Duracao);
        Assert.Equal(45, estrutura.Passos[1].Passos![0].Exercicio!.TempoSeg);
        Assert.Empty(EstruturaValidator.Validar(estrutura, Modalidade.Fortalecimento));

        var volta = PassoFormMapper.ParaForm(estrutura, UnidadeDistancia.Milha);
        Assert.Equal("8-10", volta[0].ExVolume);
        Assert.Equal("62,5", volta[0].CargaMin);
        Assert.Null(volta[0].CargaMax);
        Assert.Equal("1:30", volta[0].ExDescanso);
        Assert.Equal(MedidaExercicio.Tempo, volta[1].Passos[0].ExMedida);
        Assert.Equal("0:45", volta[1].Passos[0].ExVolume);
    }

    [Fact]
    public void Mapper_ErrosDeLeituraComPosicao()
    {
        var form = new List<PassoForm> { new() { Tipo = TipoPasso.Exercicio, ExNome = "Remada", ExSeries = "x", ExVolume = "muitas", CargaTipo = TipoCarga.Kg, CargaMin = "pesado" } };
        var erros = new List<string>();
        PassoFormMapper.ParaDominio(form, null, UnidadeDistancia.Km, erros, Modalidade.Fortalecimento);
        Assert.Contains("Passo 1: informe as séries (ex.: 3).", erros);
        Assert.Contains("Passo 1: repetições inválidas. Use 10 ou 8-12.", erros);
        Assert.Contains("Passo 1: carga inválida. Use 60 ou 62,5.", erros);
    }

    [Fact]
    public void Mapper_EmCorrida_ExercicioContinuaComDuracao()
    {
        var form = new List<PassoForm> { new() { Tipo = TipoPasso.Exercicio, DuracaoTipo = TipoDuracao.Tempo, DuracaoValor = "10:00", ExNome = "ignorado" } };
        var erros = new List<string>();
        var e = PassoFormMapper.ParaDominio(form, null, UnidadeDistancia.Km, erros);
        Assert.Empty(erros);
        Assert.Null(e.Passos[0].Exercicio);
        Assert.Equal(600, e.Passos[0].Duracao!.Valor);
    }

    [Fact]
    public void Editor_TrocarParaForca_SubstituiPassosIniciais()
    {
        var form = new TreinoForm { Tipo = TipoTreino.Forca, Passos = TreinoForm.PassosIniciais() };
        EditorPassos.Processar(form, "Input.Passos", UnidadeDistancia.Km, "/x", "modalidade", null, null, null);
        Assert.Equal([TipoPasso.Aquecimento, TipoPasso.Exercicio], form.Passos.Select(p => p.Tipo));

        // Passos já editados não são descartados.
        form.Passos[1].ExNome = "Supino";
        form.Tipo = TipoTreino.Rodagem;
        EditorPassos.Processar(form, "Input.Passos", UnidadeDistancia.Km, "/x", "modalidade", null, null, null);
        Assert.Equal("Supino", form.Passos[1].ExNome);
    }

    [Fact]
    public void Editor_AdicionarEmForca_CriaExercicio()
    {
        var form = new TreinoForm { Tipo = TipoTreino.Core, Passos = [] };
        var view = EditorPassos.Processar(form, "Input.Passos", UnidadeDistancia.Km, "/x", "adicionar", null, null, null);
        Assert.True(view.Fortalecimento);
        var p = Assert.Single(form.Passos);
        Assert.Equal(TipoPasso.Exercicio, p.Tipo);
        Assert.Equal("3", p.ExSeries);
    }

    // ---------- Estimativa, visualização e carga ----------

    [Fact]
    public void Estimativa_DuracaoPorSeriesEDescanso_SemDistancia()
    {
        // Agachamento: 4 × 9 reps × 3 s = 108 s + 3 × 90 s = 378 s. Prancha lateral em 3 voltas: 45 s × 2 lados = 90 s × 3 = 270 s.
        var e = new EstruturaTreino
        {
            Passos =
            [
                new() { Tipo = TipoPasso.Aquecimento, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 600 } },
                Exercicio(Agachamento()),
                new() { Tipo = TipoPasso.Repeticao, Vezes = 3, Passos = [Exercicio(new() { Nome = "Prancha lateral", Series = 1, TempoSeg = 45, PorLado = true })] },
            ],
        };
        var est = WorkoutEstimator.Estimar(e, modalidade: Modalidade.Fortalecimento);
        Assert.Null(est.DistanciaM);
        Assert.Equal(600 + 378 + 270, est.DuracaoSeg);
        Assert.True(est.Completa);
        Assert.Equal("≈ 20:48", est.Texto(UnidadeDistancia.Km));

        Assert.Equal((null, 600 + 378 + 270), LoadCalculator.EstimarPlanejado(e) is var (d, t) ? (d, t) : default);
    }

    [Fact]
    public void Renderer_CircuitoEmVoltasEExercicioComoLinha()
    {
        var e = new EstruturaTreino
        {
            Passos = [new() { Tipo = TipoPasso.Repeticao, Vezes = 3, Passos = [Exercicio(Agachamento())] }],
        };
        var view = WorkoutStructureRenderer.Montar(e, null, null, UnidadeDistancia.Milha, paraAtleta: false, modalidade: Modalidade.Fortalecimento);
        var circuito = Assert.Single(view.Passos);
        Assert.Equal("3 voltas", circuito.Rotulo);
        var ex = Assert.Single(circuito.Filhos);
        Assert.Equal("Agachamento livre", ex.Rotulo);
        Assert.Equal("4 × 8–10 · 60 kg · desc. 1:30", ex.Alvo);
        Assert.Null(view.Estimativa.DistanciaM);
    }

    [Fact]
    public void Carga_ForcaSomaSrpeMasNaoVolume()
    {
        var seg = new DateOnly(2026, 12, 14);
        var treinos = new List<LoadWorkout>
        {
            new(Guid.NewGuid(), seg, Modalidade.Corrida, WorkoutStatus.Completed, 8000, 2400, 8000, 2400, 280),
            new(Guid.NewGuid(), seg.AddDays(1), Modalidade.Fortalecimento, WorkoutStatus.Completed, null, 2700, null, 2700, 315),
        };
        var semana = LoadCalculator.Resumir(seg, treinos);
        Assert.Equal(595, semana.CargaSrpe);
        Assert.Equal(2, semana.TreinosRealizados);
        Assert.Equal(5100, semana.DuracaoRealSeg);
        Assert.False(semana.VolumeRealM.ContainsKey(Modalidade.Fortalecimento));
        Assert.False(semana.VolumePlanejadoM.ContainsKey(Modalidade.Fortalecimento));
        Assert.Equal(8000, semana.VolumeReal(Modalidade.Corrida));
    }

    // ---------- jsonb ----------

    [Fact]
    public void Json_IdaEVolta_ComESemExercicio()
    {
        var e = new EstruturaTreino
        {
            Passos =
            [
                new() { Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 1800 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z2" } },
                Exercicio(Agachamento()),
            ],
        };
        var json = JsonSerializer.Serialize(e, DomainJson.Options);
        Assert.Contains("\"exercicio\":{", json);
        Assert.Contains("\"tipo\":\"kg\"", json);
        Assert.Equal(1, json.Split("\"exercicio\":").Length - 1); // passo de corrida não grava exercício nulo

        var lido = JsonSerializer.Deserialize<EstruturaTreino>(json, DomainJson.Options)!;
        Assert.Null(lido.Passos[0].Exercicio);
        Assert.Equal(60m, lido.Passos[1].Exercicio!.Carga!.Min);
        Assert.Equal(90, lido.Passos[1].Exercicio!.DescansoSeg);

        // Treino antigo (sem o campo) continua abrindo.
        var antigo = JsonSerializer.Deserialize<EstruturaTreino>("""{"passos":[{"tipo":"exercicio","duracao":{"tipo":"livre"}}]}""", DomainJson.Options)!;
        Assert.Null(antigo.Passos[0].Exercicio);
    }
}
