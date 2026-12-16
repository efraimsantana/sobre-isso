using System.Text.RegularExpressions;
using CnEndurance.Web.Infrastructure;

namespace CnEndurance.Tests.Unit;

public class AppVersionTests
{
    [Fact]
    public void Atual_EhSemVerSemSufixoDeCommit()
    {
        Assert.Matches(new Regex(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$"), AppVersion.Atual);
        Assert.Equal($"v{AppVersion.Atual}", AppVersion.Exibicao);
    }
}
