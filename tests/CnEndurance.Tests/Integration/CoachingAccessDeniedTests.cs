using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Coaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>§9 — acesso indevido às telas de vínculo, ficha e grupos: responde 404 e não altera nada.</summary>
[Collection(AppCollection.Name)]
public class CoachingAccessDeniedTests(AppFixture app)
{
    [Fact]
    public async Task TreinadorSemVinculo_NaoVeFichaDoAtleta()
    {
        var coachA = await app.CriarUsuarioAsync(Roles.Coach);
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coachA.Id, atleta.Id);
        var pendente = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coachB.Id, pendente.Id, CoachingStatus.Pending);

        var cliB = await app.LoginAsync(coachB.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.GetAsync($"/atletas/{atleta.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.GetAsync($"/atletas/{pendente.Id}")).StatusCode); // pendente ainda não dá acesso
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.GetAsync($"/atletas/{Guid.NewGuid()}")).StatusCode);
        Assert.DoesNotContain(atleta.Id.ToString(), await cliB.GetStringAsync("/atletas"));
    }

    [Fact]
    public async Task OutroTreinador_NaoAceitaNemEncerraVinculoAlheio()
    {
        var coachA = await app.CriarUsuarioAsync(Roles.Coach);
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta1 = await app.CriarUsuarioAsync(Roles.Athlete);
        var atleta2 = await app.CriarUsuarioAsync(Roles.Athlete);
        var pend = await app.VincularAsync(coachA.Id, atleta1.Id, CoachingStatus.Pending);
        var ativo = await app.VincularAsync(coachA.Id, atleta2.Id);

        var cliB = await app.LoginAsync(coachB.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.PostComTokenAsync("/atletas", $"/atletas?handler=Aceitar&id={pend.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.PostComTokenAsync("/atletas", $"/atletas?handler=Recusar&id={pend.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.PostComTokenAsync("/atletas", $"/atletas/{atleta2.Id}?handler=Encerrar",
            new() { ["vinculoId"] = ativo.Id.ToString() })).StatusCode);

        Assert.Equal(CoachingStatus.Pending, (await app.VinculoAsync(coachA.Id, atleta1.Id))!.Status);
        Assert.Equal(CoachingStatus.Active, (await app.VinculoAsync(coachA.Id, atleta2.Id))!.Status);
    }

    [Fact]
    public async Task Atleta_NaoAceitaAPropriaSolicitacao_NemCancelaDeOutro()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);
        var pend = await app.VincularAsync(coach.Id, atleta.Id, CoachingStatus.Pending);

        // Atleta não tem acesso às telas de treinador (política Coach → AccessDenied).
        var cliAtleta = await app.LoginAsync(atleta.Email!);
        var atletas = await cliAtleta.GetAsync("/atletas");
        Assert.Equal(HttpStatusCode.Redirect, atletas.StatusCode);
        Assert.Contains("AccessDenied", atletas.Headers.Location!.OriginalString);
        Assert.Contains("AccessDenied", (await cliAtleta.GetAsync("/grupos")).Headers.Location!.OriginalString);
        Assert.Contains("AccessDenied", (await cliAtleta.GetAsync("/convite")).Headers.Location!.OriginalString);

        // Nem pelo serviço.
        await app.WithScopeAsync(async sp =>
            Assert.Equal(AcaoResultado.NaoEncontrado, await sp.GetRequiredService<VinculoService>().AceitarAsync(atleta.Id, pend.Id)));

        // Outro atleta não cancela a solicitação alheia.
        var cliOutro = await app.LoginAsync(outro.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await cliOutro.PostComTokenAsync("/treinadores", $"/treinadores?handler=Cancelar&id={pend.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliOutro.PostComTokenAsync("/treinadores", $"/treinadores?handler=Encerrar&id={pend.Id}")).StatusCode);
        Assert.Equal(CoachingStatus.Pending, (await app.VinculoAsync(coach.Id, atleta.Id))!.Status);
        Assert.DoesNotContain(coach.Id.ToString(), await cliOutro.GetStringAsync("/treinadores"));
    }

    [Fact]
    public async Task GrupoDeOutroTreinador_404()
    {
        var coachA = await app.CriarUsuarioAsync(Roles.Coach);
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coachA.Id, atleta.Id);
        await app.VincularAsync(coachB.Id, atleta.Id);
        var grupoA = await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<GrupoService>();
            var g = await svc.CriarAsync(coachA.Id, "Secreto", null, null);
            await svc.AdicionarAsync(coachA.Id, g.Id, atleta.Id);
            return g;
        });

        var cliB = await app.LoginAsync(coachB.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.GetAsync($"/grupos/{grupoA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.GetAsync($"/atletas?grupo={grupoA.Id}")).StatusCode);
        Assert.DoesNotContain("Secreto", await cliB.GetStringAsync("/grupos"));
        Assert.DoesNotContain("Secreto", await cliB.GetStringAsync($"/atletas/{atleta.Id}"));

        Assert.Equal(HttpStatusCode.NotFound, (await cliB.PostComTokenAsync("/grupos", $"/grupos/{grupoA.Id}",
            new() { ["Input.Nome"] = "Hackeado" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.PostComTokenAsync("/grupos", $"/grupos/{grupoA.Id}?handler=Remover",
            new() { ["athleteId"] = atleta.Id.ToString() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.PostComTokenAsync("/grupos", $"/grupos/{grupoA.Id}?handler=Excluir")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliB.PostComTokenAsync("/grupos", $"/atletas/{atleta.Id}?handler=Grupo",
            new() { ["grupoId"] = grupoA.Id.ToString(), ["membro"] = "false" })).StatusCode);

        await app.WithDbAsync(async db =>
        {
            var g = await db.AthleteGroups.AsNoTracking().SingleAsync(x => x.Id == grupoA.Id);
            Assert.Equal("Secreto", g.Nome);
            Assert.True(await db.AthleteGroupMembers.AnyAsync(m => m.GroupId == grupoA.Id && m.AthleteId == atleta.Id));
        });
    }

    [Fact]
    public async Task PerfilDeTreinadorFechado_SoParaQuemTemVinculo()
    {
        var fechado = await app.CriarUsuarioAsync(Roles.Coach);
        await app.AjustarCoachAsync(fechado.Id, c => c.AceitandoAlunos = false);
        var estranho = await app.CriarUsuarioAsync(Roles.Athlete);
        var aluno = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(fechado.Id, aluno.Id);

        Assert.Equal(HttpStatusCode.NotFound, (await (await app.LoginAsync(estranho.Email!)).GetAsync($"/treinadores/{fechado.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await (await app.LoginAsync(aluno.Email!)).GetAsync($"/treinadores/{fechado.Id}")).StatusCode);
        // Usuário que não é treinador não tem "perfil de treinador".
        Assert.Equal(HttpStatusCode.NotFound, (await (await app.LoginAsync(aluno.Email!)).GetAsync($"/treinadores/{estranho.Id}")).StatusCode);
    }
}
