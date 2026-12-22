using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;

namespace CnEndurance.Tests.Unit;

/// <summary>Seletor modalidade → tipo do formulário de treino: Descanso existe em todas as modalidades e fica na escolhida.</summary>
public class SeletorTipoTreinoTests
{
    [Theory]
    [InlineData(Modalidade.Corrida)]
    [InlineData(Modalidade.Ciclismo)]
    [InlineData(Modalidade.Fortalecimento)]
    public void Descanso_AparecePorUltimoEmTodasAsModalidades(Modalidade modalidade)
    {
        var tipos = TiposTreino.NoFormulario(modalidade).ToList();
        Assert.Equal(TipoTreino.Descanso, tipos[^1]);
        Assert.Single(tipos, TipoTreino.Descanso);
        Assert.All(tipos, t => Assert.True(TiposTreino.EhValido(modalidade, t)));
    }

    [Fact]
    public void GruposFormulario_NaoMisturaTiposDeOutraModalidade()
    {
        var grupos = TiposTreino.GruposFormulario([Modalidade.Corrida, Modalidade.Ciclismo, Modalidade.Fortalecimento]);
        Assert.DoesNotContain(TipoTreino.SweetSpot, grupos.Single(g => g.Modalidade == Modalidade.Corrida).Tipos);
        Assert.DoesNotContain(TipoTreino.Rodagem, grupos.Single(g => g.Modalidade == Modalidade.Ciclismo).Tipos);
        Assert.DoesNotContain(TipoTreino.Forca, grupos.Single(g => g.Modalidade == Modalidade.Ciclismo).Tipos);
    }

    [Theory]
    [InlineData(TipoTreino.Descanso, Modalidade.Ciclismo, Modalidade.Ciclismo)]
    [InlineData(TipoTreino.Descanso, Modalidade.Fortalecimento, Modalidade.Fortalecimento)]
    [InlineData(TipoTreino.Descanso, null, Modalidade.Corrida)]
    // Tipo próprio de uma modalidade vence a escolha (formulário adulterado ou sem JS).
    [InlineData(TipoTreino.SweetSpot, Modalidade.Corrida, Modalidade.Ciclismo)]
    [InlineData(TipoTreino.Rodagem, Modalidade.Ciclismo, Modalidade.Corrida)]
    [InlineData(TipoTreino.Forca, null, Modalidade.Fortalecimento)]
    public void ModalidadeDe_TipoEEscolha(TipoTreino tipo, Modalidade? escolhida, Modalidade esperada) =>
        Assert.Equal(esperada, TiposTreino.ModalidadeDe(tipo, escolhida));

    [Fact]
    public void TreinoForm_DescansoUsaAModalidadeEscolhida()
    {
        var form = new TreinoForm { Tipo = TipoTreino.Descanso, Modalidade = Modalidade.Ciclismo };
        Assert.Equal(Modalidade.Ciclismo, form.Modalidade);
        form.Tipo = TipoTreino.Rodagem;
        Assert.Equal(Modalidade.Corrida, form.Modalidade);
    }

    [Fact]
    public void TreinoForm_PreencherDe_GuardaAModalidadeDoTreino()
    {
        var form = new TreinoForm();
        form.PreencherDe("Folga", TipoTreino.Descanso, null, new EstruturaTreino(), UnidadeDistancia.Km, Modalidade.Ciclismo);
        Assert.Equal(Modalidade.Ciclismo, form.Modalidade);
    }
}
