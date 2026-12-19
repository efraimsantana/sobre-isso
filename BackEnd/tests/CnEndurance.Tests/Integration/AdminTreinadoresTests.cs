using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>/admin/treinadores (docs/PLANO-APROVACAO-TREINADOR.md §6.3, §11): acesso só de Admin, decisões e lista.</summary>
[Collection(AppCollection.Name)]
public partial class AdminTreinadoresTests(AppFixture app)
{
    private const string Url = "/admin/treinadores";

    private async Task<(ApplicationUser Usuario, Guid SolicitacaoId)> PendenteAsync(ApplicationUser? usuario = null)
    {
        usuario ??= await app.CriarUsuarioAsync(Roles.Athlete);
        var u = usuario;
        var r = await app.WithScopeAsync(sp => sp.GetRequiredService<SolicitacaoTreinadorService>()
            .SolicitarAsync(u.Id, new("Bio de teste.", "123456-G/SP", [Modalidade.Corrida], "Maratona", "Quero treinar aqui.")));
        Assert.Equal(MotivoSolicitar.Ok, r.Motivo);
        return (usuario, r.Solicitacao!.Id);
    }

    private Task<SolicitacaoTreinador> CarregarAsync(Guid id) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().SolicitacoesTreinador.AsNoTracking().SingleAsync(s => s.Id == id));

    private Task<bool> EhTreinadorAsync(Guid userId) =>
        app.WithScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            return await users.IsInRoleAsync((await users.FindByIdAsync(userId.ToString()))!, Roles.Coach);
        });

    /// <summary>Token antiforgery do usuário logado (meta do layout de uma página que ele acessa).</summary>
    private static async Task<string> TokenAsync(HttpClient client, string pagina)
    {
        var html = await client.GetStringAsync(pagina);
        var m = MetaTokenRegex().Match(html);
        Assert.True(m.Success, $"Token antiforgery não encontrado em {pagina}.");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    /// <summary>POST como o htmx faz: header do token e, opcionalmente, HX-Request.</summary>
    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string token, string handler, Guid id, string? motivo = null, bool htmx = true)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, $"{Url}?handler={handler}&id={id}")
        {
            Content = new FormUrlEncodedContent(motivo is null ? [] : new Dictionary<string, string> { ["motivo"] = motivo }),
        };
        req.Headers.Add("RequestVerificationToken", token);
        if (htmx) req.Headers.Add("HX-Request", "true");
        return await client.SendAsync(req);
    }

    private static async Task<string> HtmlAsync(HttpResponseMessage resp)
    {
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
    }

    private async Task<(ApplicationUser Admin, HttpClient Client, string Token)> AdminAsync()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var client = await app.LoginAsync(admin.Email!);
        return (admin, client, await TokenAsync(client, Url));
    }

    [Fact]
    public async Task AcessoIndevido_AtletaETreinador_Recebem404EmTudo()
    {
        var (_, id) = await PendenteAsync();
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var treinador = await app.CriarUsuarioAsync(Roles.Coach);

        foreach (var (usuario, paginaPropria) in new[] { (atleta, "/perfil"), (treinador, "/perfil") })
        {
            var client = await app.LoginAsync(usuario.Email!);
            foreach (var aba in new[] { "", "?aba=pendentes", "?aba=historico", "?aba=treinadores" })
                Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Url + aba)).StatusCode);

            var token = await TokenAsync(client, paginaPropria);
            foreach (var htmx in new[] { true, false })
            {
                Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, token, "Aprovar", id, htmx: htmx)).StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, token, "Recusar", id, "Não.", htmx)).StatusCode);
            }
        }

        var s = await CarregarAsync(id);
        Assert.Equal(StatusSolicitacaoTreinador.Pendente, s.Status);
        Assert.Null(s.DecididoPorId);
        Assert.False(await EhTreinadorAsync(s.UserId));
    }

    [Fact]
    public async Task Admin_VePedidoPendente_EContador()
    {
        var (candidato, id) = await PendenteAsync();
        var (_, client, _) = await AdminAsync();

        var html = await HtmlAsync(await client.GetAsync(Url));
        Assert.Contains($"id=\"sol-{id}\"", html);
        Assert.Contains(candidato.Email!, html);
        Assert.Contains("123456-G/SP", html);
        Assert.Contains("Quero treinar aqui.", html);
        Assert.Contains("data-testid=\"contador-pendentes\"", html);

        // A aba Treinadores mantém o contador e não lista o candidato (ainda não é treinador).
        var treinadores = await HtmlAsync(await client.GetAsync($"{Url}?aba=treinadores&busca={Uri.EscapeDataString(candidato.Email!)}"));
        Assert.Contains("data-testid=\"contador-pendentes\"", treinadores);
        Assert.DoesNotContain($">{candidato.Email}</div>", treinadores);
    }

    [Fact]
    public async Task Aprovar_PelaPagina_TornaTreinador_EDevolveCardDecidido()
    {
        var (candidato, id) = await PendenteAsync();
        var (admin, client, token) = await AdminAsync();

        var html = await HtmlAsync(await PostAsync(client, token, "Aprovar", id));
        Assert.Contains($"id=\"sol-{id}\"", html);
        Assert.Contains("Aprovada", html);
        Assert.Contains(admin.Nome, html);
        Assert.DoesNotContain("handler=Aprovar", html);

        var s = await CarregarAsync(id);
        Assert.Equal(StatusSolicitacaoTreinador.Aprovada, s.Status);
        Assert.Equal(admin.Id, s.DecididoPorId);
        Assert.True(await EhTreinadorAsync(candidato.Id));

        // De novo → já decidida, sem alterar nada.
        var outra = await HtmlAsync(await PostAsync(client, token, "Aprovar", id));
        Assert.Contains("Esta solicitação já foi decidida", outra);
        var recusa = await HtmlAsync(await PostAsync(client, token, "Recusar", id, "Mudei de ideia."));
        Assert.Contains("Esta solicitação já foi decidida", recusa);
        Assert.Equal(StatusSolicitacaoTreinador.Aprovada, (await CarregarAsync(id)).Status);
    }

    [Fact]
    public async Task Aprovar_SemHtmx_RedirecionaParaAPagina()
    {
        var (candidato, id) = await PendenteAsync();
        var (_, client, token) = await AdminAsync();

        var resp = await PostAsync(client, token, "Aprovar", id, htmx: false);
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.True(await EhTreinadorAsync(candidato.Id));
    }

    [Fact]
    public async Task Recusar_SemMotivo_Erro_ComMotivo_Recusada()
    {
        var (candidato, id) = await PendenteAsync();
        var (_, client, token) = await AdminAsync();

        var semMotivo = await HtmlAsync(await PostAsync(client, token, "Recusar", id, "   "));
        Assert.Contains("Informe o motivo da recusa", semMotivo);
        Assert.Contains("handler=Recusar", semMotivo); // card continua pendente, com o formulário
        Assert.Equal(StatusSolicitacaoTreinador.Pendente, (await CarregarAsync(id)).Status);

        var html = await HtmlAsync(await PostAsync(client, token, "Recusar", id, "CREF não confere."));
        Assert.Contains("Recusada", html);
        Assert.Contains("CREF não confere.", html);

        var s = await CarregarAsync(id);
        Assert.Equal(StatusSolicitacaoTreinador.Recusada, s.Status);
        Assert.Equal("CREF não confere.", s.MotivoRecusa);
        Assert.False(await EhTreinadorAsync(candidato.Id));

        // Aparece no histórico (busca pelo e-mail único).
        var historico = await HtmlAsync(await client.GetAsync($"{Url}?aba=historico&busca={Uri.EscapeDataString(candidato.Email!)}"));
        Assert.Contains($">{candidato.Email}</div>", historico);
        Assert.Contains("CREF não confere.", historico);
    }

    [Fact]
    public async Task Admin_NaoAprovaAPropriaSolicitacao()
    {
        var (admin, client, token) = await AdminAsync();
        var (_, id) = await PendenteAsync(admin);

        var html = await HtmlAsync(await PostAsync(client, token, "Aprovar", id));
        Assert.Contains("Você não pode aprovar a própria solicitação", html);
        Assert.Equal(StatusSolicitacaoTreinador.Pendente, (await CarregarAsync(id)).Status);
        Assert.False(await EhTreinadorAsync(admin.Id));
    }

    [Fact]
    public async Task Decidir_SolicitacaoInexistente_404()
    {
        var (_, client, token) = await AdminAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, token, "Aprovar", Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, token, "Recusar", Guid.NewGuid(), "Motivo")).StatusCode);
    }

    [Fact]
    public async Task AbaTreinadores_MostraAprovadoEAnterior_NaoMostraAtleta()
    {
        var (admin, client, token) = await AdminAsync();
        var (aprovado, id) = await PendenteAsync();
        await HtmlAsync(await PostAsync(client, token, "Aprovar", id));
        var anterior = await app.CriarUsuarioAsync(Roles.Coach);
        var atletaDoAnterior = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(anterior.Id, atletaDoAnterior.Id);
        var soAtleta = await app.CriarUsuarioAsync(Roles.Athlete);

        Task<string> BuscarAsync(string email) =>
            client.GetAsync($"{Url}?aba=treinadores&busca={Uri.EscapeDataString(email)}").ContinueWith(t => HtmlAsync(t.Result)).Unwrap();

        var htmlAprovado = await BuscarAsync(aprovado.Email!);
        Assert.Contains($">{aprovado.Email}</div>", htmlAprovado);
        Assert.Contains($"Aprovado por {admin.Nome} em {FusoBrasil.Hoje():dd/MM/yyyy}", htmlAprovado);
        Assert.Contains("CREF 123456-G/SP", htmlAprovado);

        var htmlAnterior = await BuscarAsync(anterior.Email!);
        Assert.Contains($">{anterior.Email}</div>", htmlAnterior);
        Assert.Contains("Anterior à aprovação", htmlAnterior);
        Assert.Contains("1 atleta ativo", htmlAnterior);

        var htmlAtleta = await BuscarAsync(soAtleta.Email!);
        Assert.DoesNotContain($">{soAtleta.Email}</div>", htmlAtleta);
        Assert.Contains("Nada encontrado para essa busca.", htmlAtleta);
    }

    [Fact]
    public async Task AlunosDoTreinador_SoAdmin_404ParaDemaisEParaNaoTreinador()
    {
        var treinador = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(treinador.Id, atleta.Id);
        var url = $"{Url}/{treinador.Id}/alunos";

        // Nem o próprio treinador nem o atleta dele acessam.
        foreach (var usuario in new[] { treinador, atleta, await app.CriarUsuarioAsync(Roles.Coach) })
        {
            var client = await app.LoginAsync(usuario.Email!);
            var resp = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
            Assert.DoesNotContain(atleta.Email!, await resp.Content.ReadAsStringAsync());
        }

        var (_, admin, _) = await AdminAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Url}/{atleta.Id}/alunos")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Url}/{Guid.NewGuid()}/alunos")).StatusCode);
    }

    [Fact]
    public async Task AlunosDoTreinador_Admin_VeAtivosPendentesEEncerrados()
    {
        var treinador = await app.CriarUsuarioAsync(Roles.Coach);
        var ativo = await app.CriarUsuarioAsync(Roles.Athlete);
        var pendente = await app.CriarUsuarioAsync(Roles.Athlete);
        var exAluno = await app.CriarUsuarioAsync(Roles.Athlete);
        var recusado = await app.CriarUsuarioAsync(Roles.Athlete);
        var deOutro = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(treinador.Id, ativo.Id);
        await app.VincularAsync(treinador.Id, pendente.Id, CoachingStatus.Pending);
        await app.VincularAsync(treinador.Id, exAluno.Id, CoachingStatus.Ended);
        await app.VincularAsync(treinador.Id, recusado.Id, CoachingStatus.Rejected);
        await app.VincularAsync((await app.CriarUsuarioAsync(Roles.Coach)).Id, deOutro.Id);

        var (_, client, _) = await AdminAsync();
        var lista = await HtmlAsync(await client.GetAsync($"{Url}?aba=treinadores&busca={Uri.EscapeDataString(treinador.Email!)}"));
        Assert.Contains($"href=\"{Url}/{treinador.Id}/alunos\"", lista);

        var html = await HtmlAsync(await client.GetAsync($"{Url}/{treinador.Id}/alunos"));
        Assert.Contains(treinador.Email!, html);
        string Secao(string testId)
        {
            var i = html.IndexOf($"data-testid=\"{testId}\"", StringComparison.Ordinal);
            Assert.True(i >= 0, testId);
            var fim = html.IndexOf("data-testid=\"alunos-", i + 1, StringComparison.Ordinal);
            return fim < 0 ? html[i..] : html[i..fim];
        }
        Assert.Contains(ativo.Email!, Secao("alunos-ativos"));
        Assert.Contains(pendente.Email!, Secao("alunos-pendentes"));
        Assert.Contains(exAluno.Email!, Secao("alunos-encerrados"));
        Assert.DoesNotContain(recusado.Email!, html);
        Assert.DoesNotContain(deOutro.Email!, html);
    }

    [GeneratedRegex("name=\"request-verification-token\" content=\"([^\"]+)\"")]
    private static partial Regex MetaTokenRegex();
}
