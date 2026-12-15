using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;

namespace CnEndurance.Tests.Unit;

public class SolicitacaoTreinadorRegrasTests
{
    [Theory]
    [InlineData(false, true, false, RegraSolicitar.Ok)]
    [InlineData(true, true, false, RegraSolicitar.JaETreinador)]
    [InlineData(true, false, true, RegraSolicitar.JaETreinador)]
    [InlineData(false, false, false, RegraSolicitar.EmailNaoConfirmado)]
    [InlineData(false, false, true, RegraSolicitar.EmailNaoConfirmado)]
    [InlineData(false, true, true, RegraSolicitar.JaPendente)]
    public void PodeSolicitar(bool ehTreinador, bool emailConfirmado, bool temPendente, RegraSolicitar esperado) =>
        Assert.Equal(esperado, SolicitacaoTreinadorRegras.PodeSolicitar(ehTreinador, emailConfirmado, temPendente));

    [Fact]
    public void PodeSolicitar_RecusaAnteriorNaoBloqueia()
    {
        // Recusada/Cancelada não contam como pendente: sem carência.
        Assert.Equal(RegraSolicitar.Ok, SolicitacaoTreinadorRegras.PodeSolicitar(ehTreinador: false, emailConfirmado: true, temPendente: false));
    }

    [Fact]
    public void PodeDecidir_PendenteDeOutroUsuario_Ok() =>
        Assert.Equal(RegraDecidir.Ok, SolicitacaoTreinadorRegras.PodeDecidir(StatusSolicitacaoTreinador.Pendente, Guid.NewGuid(), Guid.NewGuid()));

    [Theory]
    [InlineData(StatusSolicitacaoTreinador.Aprovada)]
    [InlineData(StatusSolicitacaoTreinador.Recusada)]
    [InlineData(StatusSolicitacaoTreinador.Cancelada)]
    public void PodeDecidir_NaoPendente(StatusSolicitacaoTreinador status) =>
        Assert.Equal(RegraDecidir.NaoPendente, SolicitacaoTreinadorRegras.PodeDecidir(status, Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public void PodeDecidir_PropriaSolicitacao_Autoaprovacao()
    {
        var id = Guid.NewGuid();
        Assert.Equal(RegraDecidir.Autoaprovacao, SolicitacaoTreinadorRegras.PodeDecidir(StatusSolicitacaoTreinador.Pendente, id, id));
    }

    [Fact]
    public void PodeDecidir_NaoPendenteTemPrioridadeSobreAutoaprovacao()
    {
        var id = Guid.NewGuid();
        Assert.Equal(RegraDecidir.NaoPendente, SolicitacaoTreinadorRegras.PodeDecidir(StatusSolicitacaoTreinador.Aprovada, id, id));
    }
}
