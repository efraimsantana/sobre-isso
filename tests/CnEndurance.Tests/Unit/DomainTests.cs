using System.Text.Json;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure;
using Microsoft.Extensions.Options;

namespace CnEndurance.Tests.Unit;

public class DomainTests
{
    [Theory]
    [InlineData(5, 3600, 300)]
    [InlineData(7, 2700, 315)]
    [InlineData(5, null, 0)]
    public void CargaSrpe_RpeVezesMinutos(int rpe, int? seg, int esperado) =>
        Assert.Equal(esperado, WorkoutExecution.CalcularCargaSrpe(rpe, seg));

    [Fact]
    public void Modalidades_MvpSoCorrida()
    {
        var m = new Modalidades(Options.Create(new ModalidadesOptions { Habilitadas = [Modalidade.Corrida] }));
        Assert.True(m.TipoValido(Modalidade.Corrida, TipoTreino.Intervalado));
        Assert.False(m.TipoValido(Modalidade.Ciclismo, TipoTreino.Descanso)); // modalidade desabilitada
        Assert.False(m.EstaHabilitada(Modalidade.Natacao));
    }

    [Fact]
    public void EstruturaTreino_SerializaNoFormatoDoPlano()
    {
        var estrutura = new EstruturaTreino
        {
            Passos =
            [
                new() { Tipo = TipoPasso.Aquecimento, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 900 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z1-Z2" } },
                new() { Tipo = TipoPasso.Repeticao, Vezes = 6, Passos =
                [
                    new() { Tipo = TipoPasso.Tiro, Duracao = new() { Tipo = TipoDuracao.Distancia, Valor = 800 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z5" } },
                    new() { Tipo = TipoPasso.Recuperacao, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 120 }, Alvo = new() { Tipo = TipoAlvo.Livre } },
                ] },
            ],
            Observacoes = "Manter cadência alta nos tiros.",
        };

        var json = JsonSerializer.Serialize(estrutura, DomainJson.Options);
        Assert.Contains("\"tipo\":\"aquecimento\"", json);
        Assert.Contains("\"duracao\":{\"tipo\":\"tempo\",\"valor\":900}", json);
        Assert.Contains("\"vezes\":6", json);

        var volta = JsonSerializer.Deserialize<EstruturaTreino>(json, DomainJson.Options)!;
        Assert.Equal(TipoPasso.Tiro, volta.Passos[1].Passos![0].Tipo);
    }

    [Fact]
    public void CodigoConvite_TamanhoESemAmbiguos()
    {
        var c = CodigoConvite.Gerar();
        Assert.Equal(8, c.Length);
        Assert.DoesNotContain('0', c);
        Assert.DoesNotContain('O', c);
        Assert.DoesNotContain('1', c);
        Assert.DoesNotContain('I', c);
    }
}
