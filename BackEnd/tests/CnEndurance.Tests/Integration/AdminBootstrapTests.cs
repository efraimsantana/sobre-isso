using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Papel Admin concedido pela configuração Admin:Emails (só para e-mail confirmado).</summary>
[Collection(AppCollection.Name)]
public class AdminBootstrapTests(AppFixture app)
{
    [Fact]
    public async Task GarantirTodos_DaAdminSoParaEmailConfiguradoEConfirmado_EIdempotente()
    {
        var confirmado = await CriarAsync(AppFixture.AdminConfigEmail, confirmado: true);
        var naoConfirmado = await CriarAsync(AppFixture.AdminConfigNaoConfirmadoEmail, confirmado: false);
        var foraDaConfig = await app.CriarUsuarioAsync(Roles.Athlete);

        await app.WithScopeAsync(async sp =>
        {
            var boot = sp.GetRequiredService<AdminBootstrapper>();
            Assert.Equal(1, await boot.GarantirTodosAsync());
            Assert.Equal(0, await boot.GarantirTodosAsync());
        });

        await app.WithScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True(await users.IsInRoleAsync((await users.FindByIdAsync(confirmado.Id.ToString()))!, Roles.Admin));
            Assert.False(await users.IsInRoleAsync((await users.FindByIdAsync(naoConfirmado.Id.ToString()))!, Roles.Admin));
            Assert.False(await users.IsInRoleAsync((await users.FindByIdAsync(foraDaConfig.Id.ToString()))!, Roles.Admin));
        });
    }

    private Task<ApplicationUser> CriarAsync(string email, bool confirmado) =>
        app.WithScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = confirmado, Nome = "Admin config", TermosAceitosVersao = "teste" };
            var r = await users.CreateAsync(user, TestData.Senha);
            Assert.True(r.Succeeded);
            return user;
        });
}
