using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Tests.Integration;

/// <summary>
/// Regressão do commit 6a6cd27: o link de confirmação era codificado em HTML duas vezes
/// (&amp;amp;code=) e o parâmetro "code" se perdia. Aqui o href é lido do HTML do e-mail
/// (mesmo template de produção), decodificado UMA vez — como faz um cliente de e-mail — e seguido.
/// </summary>
[Collection(AppCollection.Name)]
public partial class AccountRegistrationRegressionTests(AppFixture app)
{
    [Fact]
    public async Task LinkDeConfirmacao_DecodificadoUmaVez_ConfirmaOEmail()
    {
        var email = TestData.Email("regressao");
        var client = app.CreateBrowser();
        var cadastro = await client.PostFormAsync("/Account/Register?returnUrl=%2Fperfil", new()
        {
            ["Input.Nome"] = "Rita Regressão",
            ["Input.Email"] = email,
            ["Input.Senha"] = TestData.Senha,
            ["Input.ConfirmarSenha"] = TestData.Senha,
            ["Input.AceitoTermos"] = "true",
            ["Input.ConsentimentoDadosSaude"] = "true",
        });
        Assert.Equal(HttpStatusCode.Redirect, cadastro.StatusCode);

        var html = app.Emails.UltimoPara(email)?.Html;
        Assert.NotNull(html);
        var href = HrefRegex().Match(html);
        Assert.True(href.Success, "E-mail sem link");
        var url = WebUtility.HtmlDecode(href.Groups[1].Value); // uma única decodificação
        Assert.DoesNotContain("&amp;", url);
        var uri = new Uri(url);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
        Assert.True(query.ContainsKey("userId"));
        Assert.True(query.ContainsKey("code"), $"Parâmetro code perdido: {url}");

        var confirma = await client.GetAsync(uri.PathAndQuery);
        Assert.Equal(HttpStatusCode.OK, confirma.StatusCode);
        Assert.Contains("E-mail confirmado", await confirma.Content.ReadAsStringAsync());
        await app.WithDbAsync(async db => Assert.True((await db.Users.SingleAsync(u => u.Email == email)).EmailConfirmed));
    }

    /// <summary>Cadastro é sempre de atleta: um POST forjado com o antigo Input.Papel não dá Coach nem CoachProfile.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("Treinador")]
    [InlineData("Ambos")]
    public async Task Cadastro_SempreSoAtleta_MesmoComPapelForjado(string? papel)
    {
        var email = TestData.Email("so-atleta");
        var form = new Dictionary<string, string>
        {
            ["Input.Nome"] = "Teo Tentativa",
            ["Input.Email"] = email,
            ["Input.Senha"] = TestData.Senha,
            ["Input.ConfirmarSenha"] = TestData.Senha,
            ["Input.AceitoTermos"] = "true",
            ["Input.ConsentimentoDadosSaude"] = "true",
        };
        if (papel is not null) form["Input.Papel"] = papel;
        var resp = await app.CreateBrowser().PostFormAsync("/Account/Register", form);
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        await app.WithDbAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == email);
            var papeis = await db.UserRoles.Where(r => r.UserId == user.Id)
                .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name).ToListAsync();
            Assert.Equal([Roles.Athlete], papeis);
            Assert.True(await db.AthleteProfiles.AnyAsync(p => p.UserId == user.Id));
            Assert.False(await db.CoachProfiles.AnyAsync(p => p.UserId == user.Id));
            Assert.NotNull(user.ConsentimentoDadosSaudeEm);
        });
    }

    [Fact]
    public async Task Cadastro_SemConsentimentoDeDadosDeSaude_EhRecusado()
    {
        var email = TestData.Email("sem-consentimento");
        var resp = await app.CreateBrowser().PostFormAsync("/Account/Register", new()
        {
            ["Input.Nome"] = "Sem Consentimento",
            ["Input.Email"] = email,
            ["Input.Senha"] = TestData.Senha,
            ["Input.ConfirmarSenha"] = TestData.Senha,
            ["Input.Papel"] = "Treinador",
            ["Input.AceitoTermos"] = "true",
            ["Input.ConsentimentoDadosSaude"] = "false",
        });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        await app.WithDbAsync(async db => Assert.False(await db.Users.AnyAsync(u => u.Email == email)));
    }

    [Fact]
    public async Task PaginaDeCadastro_SemSeletorDePapel_ComAvisoParaTreinador()
    {
        var html = await app.CreateBrowser().GetStringAsync("/Account/Register");
        Assert.DoesNotContain("Input.Papel", html);
        Assert.Contains("É treinador? Crie sua conta e peça o perfil de treinador no seu perfil.", WebUtility.HtmlDecode(html));
    }

    [GeneratedRegex("href=\"([^\"]+)\"")]
    private static partial Regex HrefRegex();
}
