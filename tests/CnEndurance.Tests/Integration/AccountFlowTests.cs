using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Tests.Integration;

[Collection(AppCollection.Name)]
public class AccountFlowTests(AppFixture app)
{
    [Fact]
    public async Task Cadastro_ConfirmacaoDeEmail_E_Login()
    {
        var email = TestData.Email("cadastro");
        var client = app.CreateBrowser();

        var cadastro = await client.PostFormAsync("/Account/Register", new()
        {
            ["Input.Nome"] = "Ana Corredora",
            ["Input.Email"] = email,
            ["Input.Senha"] = TestData.Senha,
            ["Input.ConfirmarSenha"] = TestData.Senha,
            ["Input.Papel"] = "Ambos",
            ["Input.AceitoTermos"] = "true",
            ["Input.ConsentimentoDadosSaude"] = "true",
        });
        Assert.Equal(HttpStatusCode.Redirect, cadastro.StatusCode);
        Assert.Contains("/Account/RegisterConfirmation", cadastro.Headers.Location!.OriginalString);

        // Papéis, perfis e consentimento gravados.
        await app.WithDbAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Email == email);
            Assert.NotNull(user.ConsentimentoDadosSaudeEm);
            Assert.False(string.IsNullOrEmpty(user.TermosAceitosVersao));
            Assert.True(await db.AthleteProfiles.AnyAsync(p => p.UserId == user.Id));
            var coach = await db.CoachProfiles.SingleAsync(p => p.UserId == user.Id);
            Assert.Equal(8, coach.CodigoConvite.Length);
            var roles = await db.UserRoles.Where(r => r.UserId == user.Id).CountAsync();
            Assert.Equal(2, roles);
        });

        // Login antes de confirmar: bloqueado com aviso.
        var antes = await client.PostFormAsync("/Account/Login", new() { ["Input.Email"] = email, ["Input.Senha"] = TestData.Senha });
        Assert.Equal(HttpStatusCode.OK, antes.StatusCode);
        Assert.Contains("Confirme seu e-mail", await antes.Content.ReadAsStringAsync());

        // Confirma pelo link do e-mail.
        var link = app.Emails.UltimoPara(email)?.Link;
        Assert.NotNull(link);
        var confirma = await client.GetAsync(new Uri(link).PathAndQuery);
        Assert.Contains("E-mail confirmado", await confirma.Content.ReadAsStringAsync());

        // Login e acesso a página protegida.
        var logado = await app.LoginAsync(email);
        var hoje = await logado.GetAsync("/hoje");
        Assert.Equal(HttpStatusCode.OK, hoje.StatusCode);
        var html = await hoje.Content.ReadAsStringAsync();
        Assert.Contains("cn-bottom-nav", html);
        Assert.Contains("Treinador", html); // seletor de modo para quem tem os dois papéis
    }

    [Fact]
    public async Task Cadastro_SemAceiteDeTermos_EhRecusado()
    {
        var email = TestData.Email("semtermos");
        var resp = await app.CreateBrowser().PostFormAsync("/Account/Register", new()
        {
            ["Input.Nome"] = "Sem Termos",
            ["Input.Email"] = email,
            ["Input.Senha"] = TestData.Senha,
            ["Input.ConfirmarSenha"] = TestData.Senha,
            ["Input.Papel"] = "Atleta",
            ["Input.AceitoTermos"] = "false",
            ["Input.ConsentimentoDadosSaude"] = "true",
        });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        await app.WithDbAsync(async db => Assert.False(await db.Users.AnyAsync(u => u.Email == email)));
    }

    [Fact]
    public async Task PaginaProtegida_SemLogin_RedirecionaParaLogin()
    {
        var resp = await app.CreateBrowser().GetAsync("/calendario");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Contains("/Account/Login", resp.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task SeletorDeModo_TrocaNavegacao()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete, Roles.Coach);
        var client = await app.LoginAsync(user.Email!);
        Assert.Contains("/registrar", await client.GetStringAsync("/hoje")); // padrão: modo atleta

        var modo = await PostModoAsync(client, "Treinador");
        Assert.Equal(HttpStatusCode.Redirect, modo.StatusCode);
        Assert.Contains("/atletas", await client.GetStringAsync("/hoje"));
    }

    private static async Task<HttpResponseMessage> PostModoAsync(HttpClient client, string modo)
    {
        var html = await client.GetStringAsync("/hoje");
        var token = System.Text.RegularExpressions.Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        return await client.PostAsync("/Account/Mode", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["modo"] = modo,
            ["returnUrl"] = "/hoje",
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token),
        }));
    }

    [Fact]
    public async Task Health_RespondeHealthy()
    {
        var resp = await app.CreateBrowser().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await resp.Content.ReadAsStringAsync();
        Assert.Contains("\"status\":\"Healthy\"", body);
        Assert.Contains("\"postgres\":\"Healthy\"", body);
        Assert.Contains("\"storage\":\"Healthy\"", body);
    }
}
