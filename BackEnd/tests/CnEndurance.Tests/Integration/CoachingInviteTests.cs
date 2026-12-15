using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Convite: página do treinador (link + QR), /convite/{codigo} público, cadastro com returnUrl e regenerar.</summary>
[Collection(AppCollection.Name)]
public class CoachingInviteTests(AppFixture app)
{
    private Task<string> CodigoAsync(Guid coachId) =>
        app.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<CnEndurance.Web.Data.AppDbContext>();
            return await db.CoachProfiles.Where(c => c.UserId == coachId).Select(c => c.CodigoConvite).SingleAsync();
        });

    [Fact]
    public async Task PaginaDoConvite_MostraLinkEQrCode()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var codigo = await CodigoAsync(coach.Id);
        var html = await (await app.LoginAsync(coach.Email!)).GetStringAsync("/convite");
        Assert.Contains($"/convite/{codigo}", html);
        Assert.Contains("<svg", html);
        Assert.Contains("data-cn-share", html);
    }

    [Fact]
    public async Task ConvitePublico_SemLogin_LevaAoCadastro_E_ConcluiDepois()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var codigo = await CodigoAsync(coach.Id);
        var visitante = app.CreateBrowser();

        // Visitante vê o treinador e os botões de cadastro/login com returnUrl.
        var pagina = await visitante.GetAsync($"/convite/{codigo.ToLowerInvariant()}"); // código não diferencia maiúsculas
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        var html = await pagina.Content.ReadAsStringAsync();
        Assert.Contains(WebUtility.HtmlEncode(coach.Nome), html);
        var returnUrl = Uri.EscapeDataString($"/convite/{codigo}");
        Assert.Contains($"/Account/Register?returnUrl={returnUrl}", html, StringComparison.OrdinalIgnoreCase);

        // Cadastro com returnUrl → e-mail de confirmação → confirmar → login volta para o convite.
        var email = TestData.Email("convidado");
        var cadastro = await visitante.PostFormAsync($"/Account/Register?returnUrl={returnUrl}", new()
        {
            ["Input.Nome"] = "Bia Convidada",
            ["Input.Email"] = email,
            ["Input.Senha"] = TestData.Senha,
            ["Input.ConfirmarSenha"] = TestData.Senha,
            ["Input.Papel"] = "Atleta",
            ["Input.AceitoTermos"] = "true",
            ["Input.ConsentimentoDadosSaude"] = "true",
        });
        Assert.Equal(HttpStatusCode.Redirect, cadastro.StatusCode);
        var link = app.Emails.UltimoPara(email)!.Link!;
        var confirma = await visitante.GetAsync(new Uri(link).PathAndQuery);
        var htmlConfirma = await confirma.Content.ReadAsStringAsync();
        Assert.Contains("E-mail confirmado", htmlConfirma);
        Assert.Contains($"returnUrl={returnUrl}", htmlConfirma, StringComparison.OrdinalIgnoreCase);

        var login = await visitante.PostFormAsync($"/Account/Login?returnUrl={returnUrl}", new()
        {
            ["Input.Email"] = email,
            ["Input.Senha"] = TestData.Senha,
        });
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Equal($"/convite/{codigo}", login.Headers.Location!.OriginalString);

        // Logado, confirma a solicitação no convite.
        var envio = await visitante.PostFormAsync($"/convite/{codigo}", new() { ["Solicitacao.Foco"] = "10 km" });
        Assert.Equal(HttpStatusCode.Redirect, envio.StatusCode);
        var atletaId = await app.WithScopeAsync(async sp =>
            await sp.GetRequiredService<CnEndurance.Web.Data.AppDbContext>().Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        var rel = await app.VinculoAsync(coach.Id, atletaId);
        Assert.Equal(CoachingStatus.Pending, rel!.Status);
        Assert.Equal(CoachingOrigem.Convite, rel.Origem);
        Assert.Equal("10 km", rel.Foco);
        Assert.NotNull(app.Emails.UltimoPara(coach.Email!));
    }

    [Fact]
    public async Task ConvitePublico_PostSemLogin_RedirecionaParaLogin()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var codigo = await CodigoAsync(coach.Id);
        // Visitante não vê formulário; usa o token da página de login (mesma sessão anônima).
        var resp = await app.CreateBrowser().PostComTokenAsync("/Account/Login", $"/convite/{codigo}", new() { ["Solicitacao.Foco"] = "x" });
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Contains("/Account/Login", resp.Headers.Location!.OriginalString);
        Assert.Null(await app.WithScopeAsync(async sp =>
            await sp.GetRequiredService<CnEndurance.Web.Data.AppDbContext>().CoachingRelationships.FirstOrDefaultAsync(r => r.CoachId == coach.Id)));
    }

    [Fact]
    public async Task CodigoInexistente_404()
    {
        var resp = await app.CreateBrowser().GetAsync("/convite/NAOEXIST");
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Regenerar_InvalidaOCodigoAntigo()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var antigo = await CodigoAsync(coach.Id);
        var cli = await app.LoginAsync(coach.Email!);

        var resp = await cli.PostComTokenAsync("/convite", "/convite?handler=Regenerar");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var novo = await CodigoAsync(coach.Id);
        Assert.NotEqual(antigo, novo);
        Assert.Matches(new Regex("^[A-Z2-9]{8}$"), novo);

        Assert.Equal(HttpStatusCode.NotFound, (await app.CreateBrowser().GetAsync($"/convite/{antigo}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await app.CreateBrowser().GetAsync($"/convite/{novo}")).StatusCode);
    }

    [Fact]
    public async Task TreinadorAbrindoOProprioConvite_NaoConsegueSeVincular()
    {
        var ambos = await app.CriarUsuarioAsync(Roles.Athlete, Roles.Coach);
        var codigo = await CodigoAsync(ambos.Id);
        var cli = await app.LoginAsync(ambos.Email!);
        Assert.Contains("Este é o seu convite", await cli.GetStringAsync($"/convite/{codigo}"));

        await cli.PostFormAsync($"/convite/{codigo}", new());
        Assert.Null(await app.VinculoAsync(ambos.Id, ambos.Id));
    }
}
