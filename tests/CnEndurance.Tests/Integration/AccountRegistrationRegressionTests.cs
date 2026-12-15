using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Tests.Infrastructure;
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
            ["Input.Papel"] = "Atleta",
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

    [GeneratedRegex("href=\"([^\"]+)\"")]
    private static partial Regex HrefRegex();
}
