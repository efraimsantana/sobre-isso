using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>
/// Contas criadas depois do startup também ganham Admin pela configuração Admin:Emails:
/// no login (antes do cookie, para o papel entrar nas claims) e ao confirmar o e-mail.
/// </summary>
[Collection(AppCollection.Name)]
public class AdminLoginTests(AppFixture app)
{
    [Fact]
    public async Task Login_DeEmailDaConfiguracao_ConcedeAdmin()
    {
        var email = AppFixture.AdminConfigLoginEmail;
        var user = await app.WithScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, Nome = "Admin login", TermosAceitosVersao = "teste" };
            Assert.True((await users.CreateAsync(u, TestData.Senha)).Succeeded);
            await users.AddToRoleAsync(u, Roles.Athlete);
            return u;
        });
        Assert.False(await TemPapelAsync(user.Id, Roles.Admin));

        var client = await app.LoginAsync(email);

        Assert.True(await TemPapelAsync(user.Id, Roles.Admin));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/hoje")).StatusCode);
    }

    [Fact]
    public async Task Login_DeEmailForaDaConfiguracao_NaoConcedeAdmin()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.LoginAsync(user.Email!);
        Assert.False(await TemPapelAsync(user.Id, Roles.Admin));
    }

    [Fact]
    public async Task ConfirmarEmail_DeEmailDaConfiguracao_ConcedeAdmin_SemDarTreinador()
    {
        var email = AppFixture.AdminConfigConfirmacaoEmail;
        var client = app.CreateBrowser();
        var cadastro = await client.PostFormAsync("/Account/Register", new()
        {
            ["Input.Nome"] = "Admin Confirmação",
            ["Input.Email"] = email,
            ["Input.Senha"] = TestData.Senha,
            ["Input.ConfirmarSenha"] = TestData.Senha,
            ["Input.AceitoTermos"] = "true",
            ["Input.ConsentimentoDadosSaude"] = "true",
        });
        Assert.Equal(HttpStatusCode.Redirect, cadastro.StatusCode);
        var userId = await app.WithScopeAsync(async sp =>
            (await sp.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email))!.Id);
        Assert.False(await TemPapelAsync(userId, Roles.Admin)); // e-mail ainda não confirmado

        var link = app.Emails.UltimoPara(email)!.Link!;
        var confirma = await client.GetAsync(new Uri(link).PathAndQuery);
        Assert.Contains("E-mail confirmado", await confirma.Content.ReadAsStringAsync());

        Assert.True(await TemPapelAsync(userId, Roles.Admin));
        Assert.True(await TemPapelAsync(userId, Roles.Athlete));
        Assert.False(await TemPapelAsync(userId, Roles.Coach));
    }

    private Task<bool> TemPapelAsync(Guid userId, string papel) =>
        app.WithScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            return await users.IsInRoleAsync((await users.FindByIdAsync(userId.ToString()))!, papel);
        });
}
