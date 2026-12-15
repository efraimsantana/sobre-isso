using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Notifications;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Solicitação e aprovação de treinador (docs/PLANO-APROVACAO-TREINADOR.md §5, §7, §11).</summary>
[Collection(AppCollection.Name)]
public class SolicitacaoTreinadorServiceTests(AppFixture app)
{
    private static DadosSolicitacao Dados(string? cref = "123456-G/SP") =>
        new("Treino corredores há 10 anos.", cref, [Modalidade.Corrida], "Maratona, 10 km", "Quero acompanhar meus alunos aqui.");

    private Task<T> Svc<T>(Func<SolicitacaoTreinadorService, Task<T>> acao) =>
        app.WithScopeAsync(sp => acao(sp.GetRequiredService<SolicitacaoTreinadorService>()));

    private async Task<(ApplicationUser Atleta, SolicitacaoTreinador Solicitacao)> AtletaComPendenteAsync()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var r = await Svc(s => s.SolicitarAsync(atleta.Id, Dados()));
        Assert.Equal(MotivoSolicitar.Ok, r.Motivo);
        return (atleta, r.Solicitacao!);
    }

    private Task<SolicitacaoTreinador> CarregarAsync(Guid id) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().SolicitacoesTreinador.AsNoTracking().SingleAsync(s => s.Id == id));

    private Task<List<Notification>> NotificacoesAsync(Guid userId, string tipo) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && n.Tipo == tipo).ToListAsync());

    private Task<bool> EhTreinadorAsync(Guid userId) =>
        app.WithScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            return await users.IsInRoleAsync((await users.FindByIdAsync(userId.ToString()))!, Roles.Coach);
        });

    [Fact]
    public async Task Solicitar_GravaPendenteENotificaAdmins()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var (atleta, s) = await AtletaComPendenteAsync();

        var salva = await CarregarAsync(s.Id);
        Assert.Equal(StatusSolicitacaoTreinador.Pendente, salva.Status);
        Assert.Equal(atleta.Id, salva.UserId);
        Assert.Equal("123456-G/SP", salva.Cref);
        Assert.Equal([Modalidade.Corrida], salva.Modalidades);

        var avisos = await NotificacoesAsync(admin.Id, NotificationTypes.SolicitacaoTreinador);
        var aviso = Assert.Single(avisos, n => n.Mensagem.Contains(atleta.Nome));
        Assert.Equal("/admin/treinadores", aviso.Url);

        var minha = await Svc(x => x.MinhaAsync(atleta.Id));
        Assert.Equal(s.Id, minha!.Id);
        var pendentes = await Svc(x => x.PendentesAsync());
        var item = Assert.Single(pendentes, p => p.Id == s.Id);
        Assert.Equal(atleta.Nome, item.Nome);
        Assert.Equal(atleta.Email, item.Email);
    }

    [Fact]
    public async Task Solicitar_SegundaPendente_Bloqueada()
    {
        var (atleta, _) = await AtletaComPendenteAsync();
        var r = await Svc(s => s.SolicitarAsync(atleta.Id, Dados()));
        Assert.Equal(MotivoSolicitar.JaPendente, r.Motivo);
        Assert.Null(r.Solicitacao);
    }

    [Fact]
    public async Task Solicitar_EmailNaoConfirmado_Bloqueado()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.WithDbAsync(db => db.Users.Where(u => u.Id == atleta.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.EmailConfirmed, false)));

        var r = await Svc(s => s.SolicitarAsync(atleta.Id, Dados()));
        Assert.Equal(MotivoSolicitar.EmailNaoConfirmado, r.Motivo);
        Assert.Null(await Svc(s => s.MinhaAsync(atleta.Id)));
    }

    [Fact]
    public async Task Solicitar_JaTreinador_Bloqueado()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var r = await Svc(s => s.SolicitarAsync(coach.Id, Dados()));
        Assert.Equal(MotivoSolicitar.JaETreinador, r.Motivo);
    }

    [Fact]
    public async Task Solicitar_SemModalidade_ModalidadeInvalida()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var r = await Svc(s => s.SolicitarAsync(atleta.Id, Dados() with { Modalidades = [] }));
        Assert.Equal(MotivoSolicitar.ModalidadeInvalida, r.Motivo);
        Assert.Null(await Svc(s => s.MinhaAsync(atleta.Id)));
    }

    [Fact]
    public async Task Aprovar_DaPapelCoach_CopiaDados_NotificaEEnviaEmail()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var (atleta, s) = await AtletaComPendenteAsync();

        Assert.Equal(ResultadoDecisao.Ok, await Svc(x => x.AprovarAsync(s.Id, admin.Id)));

        var salva = await CarregarAsync(s.Id);
        Assert.Equal(StatusSolicitacaoTreinador.Aprovada, salva.Status);
        Assert.Equal(admin.Id, salva.DecididoPorId);
        Assert.NotNull(salva.DecididoEm);

        Assert.True(await EhTreinadorAsync(atleta.Id));
        var perfil = await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().CoachProfiles.AsNoTracking().SingleAsync(c => c.UserId == atleta.Id));
        Assert.Equal("Treino corredores há 10 anos.", perfil.Bio);
        Assert.Equal("123456-G/SP", perfil.Cref);
        Assert.Equal([Modalidade.Corrida], perfil.Modalidades);
        Assert.Equal("Maratona, 10 km", perfil.Especialidades);
        Assert.False(string.IsNullOrEmpty(perfil.CodigoConvite));

        var aviso = Assert.Single(await NotificacoesAsync(atleta.Id, NotificationTypes.TreinadorAprovado));
        Assert.Equal("/perfil?handler=AtualizarPapeis", aviso.Url);
        var email = app.Emails.UltimoPara(atleta.Email!);
        Assert.NotNull(email);
        Assert.Contains("aprovad", email.Assunto, StringComparison.OrdinalIgnoreCase);

        Assert.DoesNotContain(await Svc(x => x.PendentesAsync()), p => p.Id == s.Id);
    }

    [Fact]
    public async Task Recusar_SemMotivo_MotivoObrigatorio()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var (_, s) = await AtletaComPendenteAsync();

        Assert.Equal(ResultadoDecisao.MotivoObrigatorio, await Svc(x => x.RecusarAsync(s.Id, admin.Id, "   ")));
        Assert.Equal(StatusSolicitacaoTreinador.Pendente, (await CarregarAsync(s.Id)).Status);
    }

    [Fact]
    public async Task Recusar_GravaMotivo_NotificaEPermiteNovaSolicitacaoNaHora()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var (atleta, s) = await AtletaComPendenteAsync();

        Assert.Equal(ResultadoDecisao.Ok, await Svc(x => x.RecusarAsync(s.Id, admin.Id, "  Informe o CREF.  ")));

        var salva = await CarregarAsync(s.Id);
        Assert.Equal(StatusSolicitacaoTreinador.Recusada, salva.Status);
        Assert.Equal("Informe o CREF.", salva.MotivoRecusa);
        Assert.Equal(admin.Id, salva.DecididoPorId);
        Assert.False(await EhTreinadorAsync(atleta.Id));

        var aviso = Assert.Single(await NotificacoesAsync(atleta.Id, NotificationTypes.TreinadorRecusado));
        Assert.Equal("/perfil#treinador", aviso.Url);
        var email = app.Emails.UltimoPara(atleta.Email!);
        Assert.NotNull(email);
        Assert.Contains("Informe o CREF.", email.Html);

        var historico = await Svc(x => x.HistoricoAsync(atleta.Email, 1));
        var item = Assert.Single(historico.Itens);
        Assert.Equal(StatusSolicitacaoTreinador.Recusada, item.Status);
        Assert.Equal(admin.Nome, item.DecididoPorNome);

        var nova = await Svc(x => x.SolicitarAsync(atleta.Id, Dados()));
        Assert.Equal(MotivoSolicitar.Ok, nova.Motivo);
        Assert.Equal(nova.Solicitacao!.Id, (await Svc(x => x.MinhaAsync(atleta.Id)))!.Id);
    }

    [Fact]
    public async Task DecisaoEmDobro_JaDecidida_SemAlterar()
    {
        var admin1 = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var admin2 = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var (atleta, s) = await AtletaComPendenteAsync();

        Assert.Equal(ResultadoDecisao.Ok, await Svc(x => x.AprovarAsync(s.Id, admin1.Id)));
        Assert.Equal(ResultadoDecisao.JaDecidida, await Svc(x => x.RecusarAsync(s.Id, admin2.Id, "Tarde demais")));
        Assert.Equal(ResultadoDecisao.JaDecidida, await Svc(x => x.AprovarAsync(s.Id, admin2.Id)));

        var salva = await CarregarAsync(s.Id);
        Assert.Equal(StatusSolicitacaoTreinador.Aprovada, salva.Status);
        Assert.Equal(admin1.Id, salva.DecididoPorId);
        Assert.Null(salva.MotivoRecusa);
        Assert.Single(await NotificacoesAsync(atleta.Id, NotificationTypes.TreinadorAprovado));
        Assert.Empty(await NotificacoesAsync(atleta.Id, NotificationTypes.TreinadorRecusado));
    }

    [Fact]
    public async Task DecisoesConcorrentes_SoUmaVence()
    {
        var admin1 = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var admin2 = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var (_, s) = await AtletaComPendenteAsync();

        var resultados = await Task.WhenAll(
            Svc(x => x.AprovarAsync(s.Id, admin1.Id)),
            Svc(x => x.RecusarAsync(s.Id, admin2.Id, "Concorrência")));

        Assert.Single(resultados, r => r == ResultadoDecisao.Ok);
        Assert.Single(resultados, r => r == ResultadoDecisao.JaDecidida);
    }

    [Fact]
    public async Task Autoaprovacao_Bloqueada()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var r = await Svc(x => x.SolicitarAsync(admin.Id, Dados()));
        Assert.Equal(MotivoSolicitar.Ok, r.Motivo);

        Assert.Equal(ResultadoDecisao.Autoaprovacao, await Svc(x => x.AprovarAsync(r.Solicitacao!.Id, admin.Id)));
        Assert.Equal(ResultadoDecisao.Autoaprovacao, await Svc(x => x.RecusarAsync(r.Solicitacao!.Id, admin.Id, "Não")));
        Assert.Equal(StatusSolicitacaoTreinador.Pendente, (await CarregarAsync(r.Solicitacao!.Id)).Status);
        Assert.False(await EhTreinadorAsync(admin.Id));
    }

    [Fact]
    public async Task Decidir_Inexistente_NaoEncontrada()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        Assert.Equal(ResultadoDecisao.NaoEncontrada, await Svc(x => x.AprovarAsync(Guid.NewGuid(), admin.Id)));
        Assert.Equal(ResultadoDecisao.NaoEncontrada, await Svc(x => x.RecusarAsync(Guid.NewGuid(), admin.Id, "x")));
    }

    [Fact]
    public async Task Cancelar_SoAPropriaPendente()
    {
        var (atleta, s) = await AtletaComPendenteAsync();
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);

        Assert.False(await Svc(x => x.CancelarAsync(outro.Id)));
        Assert.Equal(StatusSolicitacaoTreinador.Pendente, (await CarregarAsync(s.Id)).Status);

        Assert.True(await Svc(x => x.CancelarAsync(atleta.Id)));
        Assert.Equal(StatusSolicitacaoTreinador.Cancelada, (await CarregarAsync(s.Id)).Status);
        Assert.False(await Svc(x => x.CancelarAsync(atleta.Id)));

        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        Assert.Equal(ResultadoDecisao.JaDecidida, await Svc(x => x.AprovarAsync(s.Id, admin.Id)));
    }

    [Fact]
    public async Task Treinadores_ListaAprovadoEDireto_ComContagens_SemSoAtleta()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var (aprovado, s) = await AtletaComPendenteAsync();
        Assert.Equal(ResultadoDecisao.Ok, await Svc(x => x.AprovarAsync(s.Id, admin.Id)));

        var direto = await app.CriarUsuarioAsync(Roles.Coach);
        var a1 = await app.CriarUsuarioAsync(Roles.Athlete);
        var a2 = await app.CriarUsuarioAsync(Roles.Athlete);
        var a3 = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(direto.Id, a1.Id);
        await app.VincularAsync(direto.Id, a2.Id);
        await app.VincularAsync(direto.Id, a3.Id, CoachingStatus.Pending);
        var encerrado = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(direto.Id, encerrado.Id, CoachingStatus.Ended);

        var pAprovado = await Svc(x => x.TreinadoresAsync(aprovado.Email, 1));
        var iAprovado = Assert.Single(pAprovado.Itens);
        Assert.Equal(aprovado.Id, iAprovado.Id);
        Assert.Equal("123456-G/SP", iAprovado.Cref);
        Assert.NotNull(iAprovado.AprovadoEm);
        Assert.Equal(admin.Nome, iAprovado.AprovadoPorNome);
        Assert.Equal(0, iAprovado.AtletasAtivos);

        var pDireto = await Svc(x => x.TreinadoresAsync(direto.Email, 1));
        var iDireto = Assert.Single(pDireto.Itens);
        Assert.Null(iDireto.AprovadoEm);
        Assert.Null(iDireto.AprovadoPorNome);
        Assert.Equal(2, iDireto.AtletasAtivos);
        Assert.Equal(1, iDireto.SolicitacoesPendentesDeAtletas);
        Assert.True(iDireto.AceitandoAlunos);

        Assert.Empty((await Svc(x => x.TreinadoresAsync(a1.Email, 1))).Itens);

        var semBusca = await Svc(x => x.TreinadoresAsync(null, 1));
        Assert.True(semBusca.Itens.Count <= SolicitacaoTreinadorService.TamanhoPagina);
        Assert.Equal(1, semBusca.PaginaAtual);
        Assert.True(semBusca.TotalPaginas >= 1);
    }
}
