using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

[Collection(AppCollection.Name)]
public class ProductionRateLimitTests(AppFixture app)
{
    /// <summary>TestServer não informa IP (sem limite); este filtro simula um cliente com IP fixo.</summary>
    private sealed class IpFixo : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => b =>
        {
            b.Use((ctx, n) => { ctx.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7"); return n(); });
            next(b);
        };
    }

    [Fact]
    public async Task Login_AcimaDoLimite_Retorna429_EGetNaoELimitado()
    {
        await using var factory = app.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimiting:AuthPorMinuto", "2");
            b.ConfigureServices(s => s.AddSingleton<IStartupFilter, IpFixo>());
        });
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var campos = () => new Dictionary<string, string> { ["Input.Email"] = "ninguem@teste.local", ["Input.Senha"] = "errada123" };

        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.PostFormAsync("/Account/Login", campos())).StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.PostFormAsync("/Account/Login", campos())).StatusCode);
        var bloqueado = await client.PostFormAsync("/Account/Login", campos());
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueado.StatusCode);
        Assert.True(bloqueado.Headers.Contains("Retry-After"));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Account/Login")).StatusCode);
    }

    [Fact]
    public async Task Perfil_PostsLimitadosPorUsuario()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete);
        await using var factory = app.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimiting:UploadPorMinuto", "2");
            b.ConfigureServices(s => s.AddSingleton<IStartupFilter, IpFixo>());
        });
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var login = await client.PostFormAsync("/Account/Login", new()
        {
            ["Input.Email"] = user.Email!, ["Input.Senha"] = TestData.Senha, ["Input.Lembrar"] = "false",
        });
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);

        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.PostFormAsync("/perfil?handler=RemoverFoto", [])).StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await client.PostFormAsync("/perfil?handler=RemoverFoto", [])).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostFormAsync("/perfil?handler=RemoverFoto", [])).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/perfil")).StatusCode);
    }
}
