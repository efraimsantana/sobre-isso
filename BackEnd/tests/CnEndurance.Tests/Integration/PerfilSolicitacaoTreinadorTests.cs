using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Card "Quero ser treinador" e refresh dos papéis no /perfil (docs/PLANO-APROVACAO-TREINADOR.md §5, §6.2, §11).</summary>
[Collection(AppCollection.Name)]
public class PerfilSolicitacaoTreinadorTests(AppFixture app)
{
    private static Dictionary<string, string> Formulario(string bio = "Treino corredores há 8 anos.") => new()
    {
        ["Solicitacao.Bio"] = bio,
        ["Solicitacao.Cref"] = "654321-G/RJ",
        ["Solicitacao.Modalidades"] = "Corrida",
        ["Solicitacao.Especialidades"] = "Trail, 21 km",
        ["Solicitacao.Mensagem"] = "Acompanho uma assessoria de corrida.",
    };

    private Task<T> Svc<T>(Func<SolicitacaoTreinadorService, Task<T>> acao) =>
        app.WithScopeAsync(sp => acao(sp.GetRequiredService<SolicitacaoTreinadorService>()));

    private Task<List<SolicitacaoTreinador>> SolicitacoesAsync(Guid userId) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().SolicitacoesTreinador.AsNoTracking()
            .Where(s => s.UserId == userId).OrderBy(s => s.CriadoEm).ToListAsync());

    [Fact]
    public async Task Atleta_EnviaSolicitacaoPeloFormulario_FicaPendente()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(atleta.Email!);

        var html = await cli.GetStringAsync("/perfil");
        Assert.Contains("id=\"treinador\"", html);
        Assert.Contains("Quero ser treinador", html);
        Assert.Contains("name=\"Solicitacao.Modalidades\" value=\"Corrida\"", html);
        Assert.DoesNotContain("AtivarTreinador", html);

        var resp = await cli.PostComTokenAsync("/perfil", "/perfil?handler=SolicitarTreinador", Formulario());
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        var s = Assert.Single(await SolicitacoesAsync(atleta.Id));
        Assert.Equal(StatusSolicitacaoTreinador.Pendente, s.Status);
        Assert.Equal("654321-G/RJ", s.Cref);
        Assert.Equal([Modalidade.Corrida], s.Modalidades);
        Assert.Equal("Trail, 21 km", s.Especialidades);
        Assert.Equal("Acompanho uma assessoria de corrida.", s.Mensagem);
    }

    [Fact]
    public async Task Solicitacao_TextoLongoOuSemModalidade_NaoGrava()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(atleta.Email!);

        var longo = await cli.PostComTokenAsync("/perfil", "/perfil?handler=SolicitarTreinador", Formulario(bio: new string('x', 2001)));
        Assert.Equal(HttpStatusCode.OK, longo.StatusCode);
        Assert.Contains("Bio muito longa", await longo.Content.ReadAsStringAsync());

        var semModalidade = Formulario();
        semModalidade.Remove("Solicitacao.Modalidades");
        var resp = await cli.PostComTokenAsync("/perfil", "/perfil?handler=SolicitarTreinador", semModalidade);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("Escolha ao menos uma modalidade disponível.", WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync()));

        Assert.Empty(await SolicitacoesAsync(atleta.Id));
    }

    [Fact]
    public async Task Pendente_MostraEstado_ECancela()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(atleta.Email!);
        await cli.PostComTokenAsync("/perfil", "/perfil?handler=SolicitarTreinador", Formulario());

        var html = await cli.GetStringAsync("/perfil");
        Assert.Contains("Solicitação enviada em", html);
        Assert.Contains("Avisaremos quando for analisada.", html);
        Assert.Contains("Cancelar solicitação", html);
        Assert.DoesNotContain("name=\"Solicitacao.Bio\"", html); // sem formulário enquanto pendente

        var resp = await cli.PostComTokenAsync("/perfil", "/perfil?handler=CancelarSolicitacao");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(StatusSolicitacaoTreinador.Cancelada, Assert.Single(await SolicitacoesAsync(atleta.Id)).Status);

        // Cancelada: o formulário volta.
        Assert.Contains("name=\"Solicitacao.Bio\"", await cli.GetStringAsync("/perfil"));
    }

    [Fact]
    public async Task HandlerAntigoAtivarTreinador_NaoDaPapelCoach()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(atleta.Email!);

        await cli.PostComTokenAsync("/perfil", "/perfil?handler=AtivarTreinador");

        await app.WithDbAsync(async db => Assert.False(await db.CoachProfiles.AnyAsync(p => p.UserId == atleta.Id)));
        await app.WithScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.False(await users.IsInRoleAsync((await users.FindByIdAsync(atleta.Id.ToString()))!, Roles.Coach));
        });
        Assert.NotEqual(HttpStatusCode.OK, (await cli.GetAsync("/atletas")).StatusCode);
    }

    [Fact]
    public async Task Recusada_MostraMotivo_EPermiteNovaSolicitacao()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(atleta.Email!);
        await cli.PostComTokenAsync("/perfil", "/perfil?handler=SolicitarTreinador", Formulario());
        var s = Assert.Single(await SolicitacoesAsync(atleta.Id));
        Assert.Equal(ResultadoDecisao.Ok, await Svc(x => x.RecusarAsync(s.Id, admin.Id, "Faltou comprovar a experiência.")));

        var html = WebUtility.HtmlDecode(await cli.GetStringAsync("/perfil"));
        Assert.Contains("não foi aprovada", html);
        Assert.Contains("Faltou comprovar a experiência.", html);
        Assert.Contains("name=\"Solicitacao.Bio\"", html);
        Assert.Contains("Treino corredores há 8 anos.", html); // formulário preenchido com o pedido anterior

        // Sem carência: já pode enviar outra.
        Assert.Equal(HttpStatusCode.Redirect, (await cli.PostComTokenAsync("/perfil", "/perfil?handler=SolicitarTreinador", Formulario())).StatusCode);
        var todas = await SolicitacoesAsync(atleta.Id);
        Assert.Equal(2, todas.Count);
        Assert.Equal(StatusSolicitacaoTreinador.Pendente, todas[^1].Status);
    }

    [Fact]
    public async Task EmailNaoConfirmado_MostraAvisoEmVezDoFormulario()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(atleta.Email!);
        await app.WithDbAsync(async db =>
            await db.Users.Where(u => u.Id == atleta.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.EmailConfirmed, false)));

        var html = await cli.GetStringAsync("/perfil");
        Assert.Contains("/Account/ResendEmailConfirmation", html);
        Assert.DoesNotContain("name=\"Solicitacao.Bio\"", html);

        var resp = await cli.PostComTokenAsync("/perfil", "/perfil?handler=SolicitarTreinador", Formulario());
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Empty(await SolicitacoesAsync(atleta.Id));
    }

    [Fact]
    public async Task Aprovado_AtualizarPapeis_DaAcessoDeTreinadorSemNovoLogin()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(atleta.Email!);
        await cli.PostComTokenAsync("/perfil", "/perfil?handler=SolicitarTreinador", Formulario());
        var s = Assert.Single(await SolicitacoesAsync(atleta.Id));
        Assert.Equal(ResultadoDecisao.Ok, await Svc(x => x.AprovarAsync(s.Id, admin.Id)));

        // O cookie ainda não tem o papel Coach.
        Assert.NotEqual(HttpStatusCode.OK, (await cli.GetAsync("/atletas")).StatusCode);

        var resp = await cli.GetAsync("/perfil?handler=AtualizarPapeis");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/perfil", resp.Headers.Location?.OriginalString);
        Assert.Contains(resp.Headers.GetValues("Set-Cookie"), c => c.StartsWith("cn_modo=Treinador"));

        Assert.Contains("Seu perfil de treinador foi aprovado!", WebUtility.HtmlDecode(await cli.GetStringAsync("/perfil")));
        Assert.Equal(HttpStatusCode.OK, (await cli.GetAsync("/atletas")).StatusCode);
    }

    [Fact]
    public async Task AtualizarPapeis_SemAprovacao_SoRedireciona()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(atleta.Email!);

        var resp = await cli.GetAsync("/perfil?handler=AtualizarPapeis");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/perfil", resp.Headers.Location?.OriginalString);
        Assert.False(resp.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c => c.StartsWith("cn_modo=")));
        Assert.DoesNotContain("foi aprovado", await cli.GetStringAsync("/perfil"));
    }

    [Fact]
    public async Task LinkAdministracao_SoParaAdmin()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coach = await app.CriarUsuarioAsync(Roles.Coach);

        Assert.Contains("href=\"/admin/treinadores\"", await (await app.LoginAsync(admin.Email!)).GetStringAsync("/perfil"));
        Assert.DoesNotContain("/admin/treinadores", await (await app.LoginAsync(atleta.Email!)).GetStringAsync("/perfil"));
        Assert.DoesNotContain("/admin/treinadores", await (await app.LoginAsync(coach.Email!)).GetStringAsync("/perfil"));
    }

    [Fact]
    public async Task Treinador_NaoVeCard_ENaoSolicita()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var cli = await app.LoginAsync(coach.Email!);

        var html = await cli.GetStringAsync("/perfil");
        Assert.DoesNotContain("Quero ser treinador", html);
        Assert.Contains("Também treina?", html); // ativar perfil de atleta continua

        var resp = await cli.PostComTokenAsync("/perfil", "/perfil?handler=SolicitarTreinador", Formulario());
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        Assert.Empty(await SolicitacoesAsync(coach.Id));
    }
}
