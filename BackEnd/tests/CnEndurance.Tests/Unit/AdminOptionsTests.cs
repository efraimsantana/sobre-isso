using CnEndurance.Web.Features.Account;

namespace CnEndurance.Tests.Unit;

public class AdminOptionsTests
{
    [Theory]
    [InlineData("admin@cn.com", true)]
    [InlineData("ADMIN@CN.COM", true)]
    [InlineData("  admin@cn.com ", true)]
    [InlineData("outro@cn.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void EhAdmin_ComparaSemCaixaEEspacos(string? email, bool esperado)
    {
        var o = new AdminOptions { Emails = [" Admin@CN.com", ""] };
        Assert.Equal(esperado, o.EhAdmin(email));
    }

    [Fact]
    public void EhAdmin_SemConfiguracao_NinguemEAdmin() =>
        Assert.False(new AdminOptions().EhAdmin("admin@cn.com"));
}
