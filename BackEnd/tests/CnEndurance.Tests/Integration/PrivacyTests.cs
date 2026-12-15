using System.IO.Compression;
using System.Net;
using System.Text;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Features.Privacy;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

[Collection(AppCollection.Name)]
public class PrivacyTests(AppFixture app)
{
    private sealed record Cenario(ApplicationUser Atleta, ScheduledWorkout Treino, string FotoKey, string MiniKey);

    /// <summary>Atleta com treino, execução, comentário, foto (no MinIO), prova, zona e notificação.</summary>
    private async Task<Cenario> CriarAtletaComDadosAsync(ApplicationUser coach, string conteudoFoto)
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var treino = new ScheduledWorkout
        {
            AthleteId = atleta.Id, CoachId = coach.Id, Data = new DateOnly(2026, 12, 1), Nome = $"Longão {atleta.Id:N}",
            Tipo = TipoTreino.Longao, Status = WorkoutStatus.Completed,
        };
        var fotoKey = $"fotos/{atleta.Id:N}/{Guid.NewGuid():N}.jpg";
        var miniKey = fotoKey.Replace(".jpg", "_thumb.jpg");
        var storage = app.Services.GetRequiredService<IFileStorage>();
        await storage.UploadAsync(fotoKey, new MemoryStream(Encoding.UTF8.GetBytes(conteudoFoto)), "image/jpeg");
        await storage.UploadAsync(miniKey, new MemoryStream("mini"u8.ToArray()), "image/jpeg");

        await app.WithDbAsync(async db =>
        {
            db.ScheduledWorkouts.Add(treino);
            db.WorkoutExecutions.Add(new WorkoutExecution { ScheduledWorkoutId = treino.Id, Rpe = 6, Sensacao = 4, DuracaoRealSeg = 5400, Comentario = $"Senti o joelho {atleta.Id:N}" });
            db.WorkoutComments.Add(new WorkoutComment { ScheduledWorkoutId = treino.Id, AutorId = atleta.Id, Texto = "Foi duro!" });
            db.WorkoutComments.Add(new WorkoutComment { ScheduledWorkoutId = treino.Id, AutorId = coach.Id, Texto = "Boa, segue o plano." });
            db.WorkoutPhotos.Add(new WorkoutPhoto { ScheduledWorkoutId = treino.Id, UploadedById = atleta.Id, ChaveArquivo = fotoKey, ChaveMiniatura = miniKey, Largura = 10, Altura = 10, TamanhoBytes = 10 });
            db.AthleteGoals.Add(new AthleteGoal { AthleteId = atleta.Id, CriadoPorId = coach.Id, Nome = "Meia de SP", Data = new DateOnly(2027, 4, 1) });
            db.AthleteZones.Add(new AthleteZones { AthleteId = atleta.Id, PaceLimiarSegKm = 270, AtualizadoPorId = coach.Id });
            db.Notifications.Add(new Notification { UserId = atleta.Id, Tipo = NotificationTypes.NovoTreino, Titulo = $"Notif {atleta.Id:N}" });
            db.PushSubscriptions.Add(new PushSubscription { UserId = atleta.Id, Endpoint = $"https://push.example.test/{Guid.NewGuid():N}", P256dh = "p", Auth = "a" });
            await db.SaveChangesAsync();
        });
        return new Cenario(atleta, treino, fotoKey, miniKey);
    }

    [Fact]
    public async Task Exportar_ContemSoDadosDoUsuario_EFotosNoZip()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var a = await CriarAtletaComDadosAsync(coach, "foto-do-atleta-A");
        var b = await CriarAtletaComDadosAsync(coach, "foto-do-atleta-B");

        var client = await app.LoginAsync(a.Atleta.Email!);
        var resp = await client.GetAsync("/privacidade?handler=Exportar");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("application/zip", resp.Content.Headers.ContentType?.MediaType);

        using var zip = new ZipArchive(await resp.Content.ReadAsStreamAsync(), ZipArchiveMode.Read);
        var json = await new StreamReader(zip.GetEntry(PrivacyService.ArquivoDados)!.Open()).ReadToEndAsync();

        // Dados do A…
        Assert.Contains(a.Atleta.Email!, json);
        Assert.Contains(a.Treino.Id.ToString(), json);
        Assert.Contains($"Senti o joelho {a.Atleta.Id:N}", json);
        Assert.Contains("Meia de SP", json);
        Assert.Contains($"Notif {a.Atleta.Id:N}", json);
        Assert.Contains("\"paceLimiarSegKm\": 270", json);
        // …e nada do B nem dados pessoais do treinador além do nome.
        Assert.DoesNotContain(b.Atleta.Id.ToString("N"), json);
        Assert.DoesNotContain(b.Atleta.Id.ToString(), json);
        Assert.DoesNotContain(b.Atleta.Email!, json);
        Assert.DoesNotContain(b.Treino.Id.ToString(), json);
        Assert.DoesNotContain(coach.Email!, json);
        Assert.DoesNotContain("PasswordHash", json, StringComparison.OrdinalIgnoreCase);

        var fotos = zip.Entries.Where(e => e.FullName.StartsWith("fotos/")).ToList();
        var foto = Assert.Single(fotos);
        Assert.Equal("foto-do-atleta-A", await new StreamReader(foto.Open()).ReadToEndAsync());
    }

    [Fact]
    public async Task Excluir_ComSenhaErrada_NaoExclui()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var a = await CriarAtletaComDadosAsync(coach, "x");
        var client = await app.LoginAsync(a.Atleta.Email!);

        var resp = await client.PostFormAsync("/privacidade?handler=Excluir", new()
        {
            ["Exclusao.Senha"] = "senha-errada",
            ["Exclusao.Entendi"] = "true",
        });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("Senha incorreta", await resp.Content.ReadAsStringAsync());
        await app.WithDbAsync(async db => Assert.True(await db.Users.AnyAsync(u => u.Id == a.Atleta.Id)));
        Assert.True(await app.Services.GetRequiredService<IFileStorage>().ExistsAsync(a.FotoKey));
    }

    [Fact]
    public async Task Excluir_Atleta_RemoveDadosEObjetos_EAvisaTreinador()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var a = await CriarAtletaComDadosAsync(coach, "foto-A");
        var b = await CriarAtletaComDadosAsync(coach, "foto-B");
        var client = await app.LoginAsync(a.Atleta.Email!);

        var resp = await client.PostFormAsync("/privacidade?handler=Excluir", new()
        {
            ["Exclusao.Senha"] = TestData.Senha,
            ["Exclusao.Entendi"] = "true",
        });
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/privacidade/conta-excluida", resp.Headers.Location!.OriginalString);

        var id = a.Atleta.Id;
        await app.WithDbAsync(async db =>
        {
            Assert.False(await db.Users.AnyAsync(u => u.Id == id));
            Assert.False(await db.ScheduledWorkouts.AnyAsync(w => w.AthleteId == id));
            Assert.False(await db.WorkoutExecutions.AnyAsync(e => e.ScheduledWorkoutId == a.Treino.Id));
            Assert.False(await db.WorkoutComments.AnyAsync(c => c.ScheduledWorkoutId == a.Treino.Id));
            Assert.False(await db.WorkoutPhotos.AnyAsync(p => p.ScheduledWorkoutId == a.Treino.Id));
            Assert.False(await db.AthleteGoals.AnyAsync(g => g.AthleteId == id));
            Assert.False(await db.AthleteZones.AnyAsync(z => z.AthleteId == id));
            Assert.False(await db.Notifications.AnyAsync(n => n.UserId == id));
            Assert.False(await db.PushSubscriptions.AnyAsync(s => s.UserId == id));
            Assert.False(await db.CoachingRelationships.AnyAsync(r => r.AthleteId == id));
            Assert.False(await db.AthleteProfiles.AnyAsync(p => p.UserId == id));

            // Dados do outro atleta e o treinador continuam.
            Assert.True(await db.ScheduledWorkouts.AnyAsync(w => w.Id == b.Treino.Id));
            Assert.True(await db.WorkoutPhotos.AnyAsync(p => p.ScheduledWorkoutId == b.Treino.Id));
            Assert.True(await db.Users.AnyAsync(u => u.Id == coach.Id));
            Assert.True(await db.Notifications.AnyAsync(n => n.UserId == coach.Id && n.Tipo == NotificationTypes.VinculoEncerrado));
        });

        var storage = app.Services.GetRequiredService<IFileStorage>();
        Assert.False(await storage.ExistsAsync(a.FotoKey));
        Assert.False(await storage.ExistsAsync(a.MiniKey));
        Assert.True(await storage.ExistsAsync(b.FotoKey));

        // Sessão encerrada.
        var depois = await client.GetAsync("/privacidade");
        Assert.Equal(HttpStatusCode.Redirect, depois.StatusCode);
    }

    [Fact]
    public async Task Excluir_TreinadorComTreinosPrescritos_AnonimizaEPreservaHistoricoDoAtleta()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var a = await CriarAtletaComDadosAsync(coach, "foto");
        var coachEmail = coach.Email!;

        var resultado = await app.WithScopeAsync(sp => sp.GetRequiredService<IPrivacyService>().DeleteAccountAsync(coach.Id));
        Assert.True(resultado.Anonimizado);

        await app.WithDbAsync(async db =>
        {
            var u = await db.Users.SingleAsync(x => x.Id == coach.Id);
            Assert.Equal("Conta excluída", u.Nome);
            Assert.EndsWith(PrivacyService.EmailAnonimoDominio, u.Email);
            Assert.Null(u.PasswordHash);
            Assert.False(await db.UserRoles.AnyAsync(r => r.UserId == coach.Id));
            Assert.False(await db.CoachProfiles.AnyAsync(p => p.UserId == coach.Id));
            Assert.False(await db.WorkoutComments.AnyAsync(c => c.AutorId == coach.Id));

            // Histórico do atleta preservado; vínculo encerrado; zonas sem o "atualizado por".
            Assert.True(await db.ScheduledWorkouts.AnyAsync(w => w.Id == a.Treino.Id));
            Assert.True(await db.WorkoutExecutions.AnyAsync(e => e.ScheduledWorkoutId == a.Treino.Id));
            var rel = await db.CoachingRelationships.SingleAsync(r => r.CoachId == coach.Id && r.AthleteId == a.Atleta.Id);
            Assert.Equal(CoachingStatus.Ended, rel.Status);
            Assert.Null((await db.AthleteZones.SingleAsync(z => z.AthleteId == a.Atleta.Id)).AtualizadoPorId);
            Assert.True(await db.Notifications.AnyAsync(n => n.UserId == a.Atleta.Id && n.Tipo == NotificationTypes.VinculoEncerrado));
        });
        Assert.True(await app.Services.GetRequiredService<IFileStorage>().ExistsAsync(a.FotoKey)); // foto é do atleta

        await Assert.ThrowsAsync<InvalidOperationException>(() => app.LoginAsync(coachEmail));
    }

    [Fact]
    public async Task Paginas_PublicasEPrivadas()
    {
        var anonimo = app.CreateBrowser();
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync("/termos")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync("/privacidade/politica")).StatusCode);
        Assert.Contains("Rascunho jurídico", await anonimo.GetStringAsync("/privacidade/politica"));

        var privada = await anonimo.GetAsync("/privacidade");
        Assert.Equal(HttpStatusCode.Redirect, privada.StatusCode);
        var export = await anonimo.GetAsync("/privacidade?handler=Exportar");
        Assert.Equal(HttpStatusCode.Redirect, export.StatusCode);
    }

    [Fact]
    public async Task Consentimento_RetirarERegistrar()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(user.Email!);

        await client.PostFormAsync("/privacidade?handler=ConsentimentoSaude", new() { ["autorizar"] = "true" });
        await app.WithDbAsync(async db => Assert.NotNull((await db.Users.SingleAsync(u => u.Id == user.Id)).ConsentimentoDadosSaudeEm));

        await client.PostFormAsync("/privacidade?handler=ConsentimentoSaude", new() { ["autorizar"] = "false" });
        await app.WithDbAsync(async db => Assert.Null((await db.Users.SingleAsync(u => u.Id == user.Id)).ConsentimentoDadosSaudeEm));

        await client.PostFormAsync("/privacidade?handler=AceitarTermos", []);
        await app.WithDbAsync(async db => Assert.Equal(
            CnEndurance.Web.Features.Account.AccountConstants.TermosVersaoAtual,
            (await db.Users.SingleAsync(u => u.Id == user.Id)).TermosAceitosVersao));
    }
}
