using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Coaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Ciclo do vínculo pelas páginas: busca → solicitação → aceitar/recusar/cancelar/encerrar.</summary>
[Collection(AppCollection.Name)]
public class CoachingFlowTests(AppFixture app)
{
    private static string Termo() => "esp" + Guid.NewGuid().ToString("N")[..10];

    [Fact]
    public async Task Busca_Solicitacao_Email_Aceite_E_Encerramento()
    {
        var termo = Termo();
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.AjustarCoachAsync(coach.Id, c => c.Especialidades = $"Maratona, {termo}");

        // Busca por especialidade encontra o treinador.
        var cliAtleta = await app.LoginAsync(atleta.Email!);
        var busca = await cliAtleta.GetStringAsync($"/treinadores/buscar?q={termo}");
        Assert.Contains($"/treinadores/{coach.Id}", busca);

        // Solicita com foco e mensagem.
        var resp = await cliAtleta.PostFormAsync($"/treinadores/{coach.Id}", new()
        {
            ["Solicitacao.Foco"] = "Maratona",
            ["Solicitacao.Mensagem"] = "Quero baixar de 4h!",
        });
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        var rel = await app.VinculoAsync(coach.Id, atleta.Id);
        Assert.NotNull(rel);
        Assert.Equal(CoachingStatus.Pending, rel.Status);
        Assert.Equal(CoachingOrigem.Busca, rel.Origem);
        Assert.Equal("Maratona", rel.Foco);

        // E-mail ao treinador.
        var email = app.Emails.UltimoPara(coach.Email!);
        Assert.NotNull(email);
        Assert.Contains("solicitação", email.Assunto, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("/atletas", email.Link);
        await AssertNotificacaoAsync(coach.Id, "SolicitacaoVinculo", "/atletas");

        // Treinador vê a pendência e aceita.
        var cliCoach = await app.LoginAsync(coach.Email!);
        Assert.Contains("Quero baixar de 4h!", await cliCoach.GetStringAsync("/atletas"));
        var aceite = await cliCoach.PostComTokenAsync("/atletas", $"/atletas?handler=Aceitar&id={rel.Id}");
        Assert.Equal(HttpStatusCode.Redirect, aceite.StatusCode);
        Assert.Equal(CoachingStatus.Active, (await app.VinculoAsync(coach.Id, atleta.Id))!.Status);
        await AssertNotificacaoAsync(atleta.Id, "VinculoAceito", "/treinadores");

        // Ficha do atleta e "meus treinadores".
        Assert.Equal(HttpStatusCode.OK, (await cliCoach.GetAsync($"/atletas/{atleta.Id}")).StatusCode);
        Assert.Contains($"/treinadores/{coach.Id}", await cliAtleta.GetStringAsync("/treinadores"));

        // Atleta encerra → treinador perde a ficha.
        var fim = await cliAtleta.PostComTokenAsync("/treinadores", $"/treinadores?handler=Encerrar&id={rel.Id}");
        Assert.Equal(HttpStatusCode.Redirect, fim.StatusCode);
        var encerrado = await app.VinculoAsync(coach.Id, atleta.Id);
        Assert.Equal(CoachingStatus.Ended, encerrado!.Status);
        Assert.NotNull(encerrado.EncerradoEm);
        await AssertNotificacaoAsync(coach.Id, "VinculoEncerrado", "/atletas");
        Assert.Equal(HttpStatusCode.NotFound, (await cliCoach.GetAsync($"/atletas/{atleta.Id}")).StatusCode);

        // Depois de encerrado, pode pedir de novo (histórico + novo pendente).
        var deNovo = await cliAtleta.PostFormAsync($"/treinadores/{coach.Id}", new() { ["Solicitacao.Foco"] = "" });
        Assert.Equal(HttpStatusCode.Redirect, deNovo.StatusCode);
        await app.WithDbAsync(async db =>
            Assert.Equal(2, await db.CoachingRelationships.CountAsync(r => r.CoachId == coach.Id && r.AthleteId == atleta.Id)));
    }

    [Fact]
    public async Task Recusar_E_Cancelar()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta1 = await app.CriarUsuarioAsync(Roles.Athlete);
        var atleta2 = await app.CriarUsuarioAsync(Roles.Athlete);
        var r1 = await app.VincularAsync(coach.Id, atleta1.Id, CoachingStatus.Pending);
        var r2 = await app.VincularAsync(coach.Id, atleta2.Id, CoachingStatus.Pending);

        var cliCoach = await app.LoginAsync(coach.Email!);
        await cliCoach.PostComTokenAsync("/atletas", $"/atletas?handler=Recusar&id={r1.Id}");
        var recusado = await app.VinculoAsync(coach.Id, atleta1.Id);
        Assert.Equal(CoachingStatus.Rejected, recusado!.Status);
        Assert.NotNull(recusado.RespondidoEm);
        await app.WithDbAsync(async db => Assert.False(await db.Notifications.AnyAsync(n => n.UserId == atleta1.Id))); // recusa não avisa

        var cliAtleta2 = await app.LoginAsync(atleta2.Email!);
        await cliAtleta2.PostComTokenAsync("/treinadores", $"/treinadores?handler=Cancelar&id={r2.Id}");
        Assert.Equal(CoachingStatus.Cancelled, (await app.VinculoAsync(coach.Id, atleta2.Id))!.Status);

        // Aceitar algo já recusado não muda nada.
        await cliCoach.PostComTokenAsync("/atletas", $"/atletas?handler=Aceitar&id={r1.Id}");
        Assert.Equal(CoachingStatus.Rejected, (await app.VinculoAsync(coach.Id, atleta1.Id))!.Status);
    }

    [Fact]
    public async Task AtletaPodeTerVariosTreinadoresAtivos()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coachA = await app.CriarUsuarioAsync(Roles.Coach);
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coachA.Id, atleta.Id);

        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<VinculoService>();
            var r = await svc.SolicitarAsync(atleta.Id, coachB.Id, "Fortalecimento", null, CoachingOrigem.Busca);
            Assert.True(r.Ok);
            Assert.Equal(AcaoResultado.Ok, await svc.AceitarAsync(coachB.Id, r.Vinculo!.Id));
        });

        var html = await (await app.LoginAsync(atleta.Email!)).GetStringAsync("/treinadores");
        Assert.Contains($"/treinadores/{coachA.Id}", html);
        Assert.Contains($"/treinadores/{coachB.Id}", html);
    }

    [Fact]
    public async Task Solicitacao_RegrasDeNegocio()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var ambos = await app.CriarUsuarioAsync(Roles.Athlete, Roles.Coach);
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var fechado = await app.CriarUsuarioAsync(Roles.Coach);
        var soTreinador = await app.CriarUsuarioAsync(Roles.Coach);
        await app.AjustarCoachAsync(fechado.Id, c => c.AceitandoAlunos = false);

        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<VinculoService>();
            Assert.Equal(SolicitacaoErro.SiMesmo, (await svc.SolicitarAsync(ambos.Id, ambos.Id, null, null, CoachingOrigem.Busca)).Erro);
            Assert.Equal(SolicitacaoErro.NaoEhAtleta, (await svc.SolicitarAsync(soTreinador.Id, coach.Id, null, null, CoachingOrigem.Busca)).Erro);
            Assert.Equal(SolicitacaoErro.TreinadorIndisponivel, (await svc.SolicitarAsync(atleta.Id, Guid.NewGuid(), null, null, CoachingOrigem.Busca)).Erro);
            Assert.Equal(SolicitacaoErro.TreinadorIndisponivel, (await svc.SolicitarAsync(atleta.Id, fechado.Id, null, null, CoachingOrigem.Busca)).Erro);
            // Atleta que não é treinador não pode ser "treinador" de ninguém.
            Assert.Equal(SolicitacaoErro.TreinadorIndisponivel, (await svc.SolicitarAsync(ambos.Id, atleta.Id, null, null, CoachingOrigem.Busca)).Erro);

            Assert.True((await svc.SolicitarAsync(atleta.Id, coach.Id, null, null, CoachingOrigem.Busca)).Ok);
            Assert.Equal(SolicitacaoErro.JaExiste, (await svc.SolicitarAsync(atleta.Id, coach.Id, null, null, CoachingOrigem.Busca)).Erro);

            // Convite vale mesmo com "aceitando alunos" desligado.
            Assert.True((await svc.SolicitarAsync(atleta.Id, fechado.Id, null, null, CoachingOrigem.Convite)).Ok);
        });
    }

    [Fact]
    public async Task Busca_EscondeQuemNaoAceita_EmailNaoConfirmado_E_OProprioUsuario()
    {
        var termo = Termo();
        var visivel = await app.CriarUsuarioAsync(Roles.Coach);
        var fechado = await app.CriarUsuarioAsync(Roles.Coach);
        var naoConfirmado = await app.CriarUsuarioAsync(Roles.Coach);
        var euMesmo = await app.CriarUsuarioAsync(Roles.Athlete, Roles.Coach);
        foreach (var c in new[] { visivel, fechado, naoConfirmado, euMesmo })
            await app.AjustarCoachAsync(c.Id, p => p.Especialidades = termo);
        await app.AjustarCoachAsync(fechado.Id, p => p.AceitandoAlunos = false);
        await app.WithDbAsync(async db =>
        {
            var u = await db.Users.SingleAsync(x => x.Id == naoConfirmado.Id);
            u.EmailConfirmed = false;
            await db.SaveChangesAsync();
        });

        var html = await (await app.LoginAsync(euMesmo.Email!)).GetStringAsync($"/treinadores/buscar?q={termo}");
        Assert.Contains($"/treinadores/{visivel.Id}", html);
        Assert.DoesNotContain($"/treinadores/{fechado.Id}", html);
        Assert.DoesNotContain($"/treinadores/{naoConfirmado.Id}", html);
        Assert.DoesNotContain($"/treinadores/{euMesmo.Id}", html);

        // Curinga do LIKE não vira "buscar tudo".
        var curinga = await (await app.LoginAsync(euMesmo.Email!)).GetStringAsync("/treinadores/buscar?q=%25%25%25" + termo);
        Assert.DoesNotContain($"/treinadores/{visivel.Id}", curinga);
    }

    private Task AssertNotificacaoAsync(Guid userId, string tipo, string url) =>
        app.WithDbAsync(async db => Assert.True(
            await db.Notifications.AnyAsync(n => n.UserId == userId && n.Tipo == tipo && n.Url == url),
            $"Notificação {tipo} não encontrada para {userId}"));
}
