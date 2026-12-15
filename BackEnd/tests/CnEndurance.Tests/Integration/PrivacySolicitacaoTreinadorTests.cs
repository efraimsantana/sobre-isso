using System.IO.Compression;
using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Privacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>LGPD das solicitações de treinador: entram na exportação e saem na exclusão da conta.</summary>
[Collection(AppCollection.Name)]
public class PrivacySolicitacaoTreinadorTests(AppFixture app)
{
    private Task<SolicitacaoTreinador> CriarSolicitacaoAsync(Guid userId, StatusSolicitacaoTreinador status,
        Guid? decididoPorId = null, string? motivo = null, string? mensagem = null) =>
        app.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<CnEndurance.Web.Data.AppDbContext>();
            var s = new SolicitacaoTreinador
            {
                UserId = userId,
                Bio = "Treino corredores de rua",
                Cref = "012345-G/SP",
                Especialidades = "Maratona",
                Mensagem = mensagem ?? $"Mensagem {Guid.NewGuid():N}",
                Status = status,
                DecididoPorId = decididoPorId,
                DecididoEm = decididoPorId is null ? null : DateTime.UtcNow,
                MotivoRecusa = motivo,
            };
            db.SolicitacoesTreinador.Add(s);
            await db.SaveChangesAsync();
            return s;
        });

    [Fact]
    public async Task Exportar_ContemSolicitacoes_SemDadosDoAdmin()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var motivo = $"Falta experiência {Guid.NewGuid():N}";
        var recusada = await CriarSolicitacaoAsync(atleta.Id, StatusSolicitacaoTreinador.Recusada, admin.Id, motivo);
        var pendente = await CriarSolicitacaoAsync(atleta.Id, StatusSolicitacaoTreinador.Pendente, mensagem: $"De novo {atleta.Id:N}");
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);
        var deOutro = await CriarSolicitacaoAsync(outro.Id, StatusSolicitacaoTreinador.Pendente);

        var client = await app.LoginAsync(atleta.Email!);
        var resp = await client.GetAsync("/privacidade?handler=Exportar");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        using var zip = new ZipArchive(await resp.Content.ReadAsStreamAsync(), ZipArchiveMode.Read);
        var json = await new StreamReader(zip.GetEntry(PrivacyService.ArquivoDados)!.Open()).ReadToEndAsync();

        Assert.Contains("\"solicitacoesTreinador\"", json);
        Assert.Contains(recusada.Id.ToString(), json);
        Assert.Contains(pendente.Id.ToString(), json);
        Assert.Contains(motivo, json);
        Assert.Contains($"De novo {atleta.Id:N}", json);
        Assert.Contains("012345-G/SP", json);
        Assert.Contains("\"Recusada\"", json);
        Assert.Contains("\"Pendente\"", json);
        Assert.Contains("\"decididoEm\"", json);
        // Nada do admin que decidiu, nem de outros usuários.
        Assert.DoesNotContain(admin.Id.ToString(), json);
        Assert.DoesNotContain(admin.Email!, json);
        Assert.DoesNotContain(admin.Nome, json);
        Assert.DoesNotContain("decididoPor", json);
        Assert.DoesNotContain(deOutro.Id.ToString(), json);
    }

    [Fact]
    public async Task Excluir_Solicitante_ApagaAsSolicitacoesDele()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await CriarSolicitacaoAsync(atleta.Id, StatusSolicitacaoTreinador.Recusada, admin.Id, "Motivo");
        await CriarSolicitacaoAsync(atleta.Id, StatusSolicitacaoTreinador.Pendente);
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);
        var deOutro = await CriarSolicitacaoAsync(outro.Id, StatusSolicitacaoTreinador.Pendente);

        var resultado = await app.WithScopeAsync(sp => sp.GetRequiredService<IPrivacyService>().DeleteAccountAsync(atleta.Id));
        Assert.False(resultado.Anonimizado);

        await app.WithDbAsync(async db =>
        {
            Assert.False(await db.SolicitacoesTreinador.AnyAsync(s => s.UserId == atleta.Id));
            Assert.True(await db.SolicitacoesTreinador.AnyAsync(s => s.Id == deOutro.Id));
        });
    }

    [Fact]
    public async Task Excluir_AdminQueDecidiu_RemoveSoOAutorDaDecisao()
    {
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Athlete);
        var solicitante = await app.CriarUsuarioAsync(Roles.Athlete);
        var decidida = await CriarSolicitacaoAsync(solicitante.Id, StatusSolicitacaoTreinador.Recusada, admin.Id, "Motivo");

        var resultado = await app.WithScopeAsync(sp => sp.GetRequiredService<IPrivacyService>().DeleteAccountAsync(admin.Id));
        Assert.False(resultado.Anonimizado);

        await app.WithDbAsync(async db =>
        {
            Assert.False(await db.Users.AnyAsync(u => u.Id == admin.Id));
            var s = await db.SolicitacoesTreinador.SingleAsync(x => x.Id == decidida.Id);
            Assert.Null(s.DecididoPorId);
            Assert.Equal(StatusSolicitacaoTreinador.Recusada, s.Status);
            Assert.NotNull(s.DecididoEm);
            Assert.Equal("Motivo", s.MotivoRecusa);
        });
    }

    [Fact]
    public async Task Excluir_AdminTreinadorAnonimizado_RemoveOAutorDaDecisao()
    {
        // Treinador com treino prescrito → conta anonimizada (a linha do usuário fica; o FK SetNull não dispara).
        var admin = await app.CriarUsuarioAsync(Roles.Admin, Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(admin.Id, atleta.Id);
        await app.WithDbAsync(async db =>
        {
            db.ScheduledWorkouts.Add(new ScheduledWorkout
            {
                AthleteId = atleta.Id, CoachId = admin.Id, Data = new DateOnly(2026, 12, 2), Nome = "Rodagem", Tipo = TipoTreino.Rodagem,
            });
            await db.SaveChangesAsync();
        });
        var solicitante = await app.CriarUsuarioAsync(Roles.Athlete);
        var decidida = await CriarSolicitacaoAsync(solicitante.Id, StatusSolicitacaoTreinador.Aprovada, admin.Id);

        var resultado = await app.WithScopeAsync(sp => sp.GetRequiredService<IPrivacyService>().DeleteAccountAsync(admin.Id));
        Assert.True(resultado.Anonimizado);

        await app.WithDbAsync(async db =>
        {
            Assert.True(await db.Users.AnyAsync(u => u.Id == admin.Id));
            Assert.Null((await db.SolicitacoesTreinador.SingleAsync(x => x.Id == decidida.Id)).DecididoPorId);
        });
    }
}
