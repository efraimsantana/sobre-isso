using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Privacy;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>
/// Matriz de acesso do treino próprio (CoachId == AthleteId): o atleta cadastra e gerencia os SEUS treinos, nunca altera os
/// do treinador; ninguém mais altera ou avalia o treino próprio; nada disso notifica ninguém (§5).
/// </summary>
[Collection(AppCollection.Name)]
public class TreinoProprioAccessTests(AppFixture app)
{
    private static readonly ConteudoTreino Conteudo = new("Rodagem leve", TipoTreino.Rodagem, null, new EstruturaTreino
    {
        Passos = [new() { Tipo = TipoPasso.Aquecimento, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 1800 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z2" } }],
    });

    private static DateOnly Futuro => Datas.Hoje().AddDays(10);

    private Task<T> Com<T>(Func<IPrescriptionService, Task<T>> f) =>
        app.WithScopeAsync(sp => f(sp.GetRequiredService<IPrescriptionService>()));

    private sealed record Cenario(ApplicationUser Atleta, ApplicationUser Coach, ApplicationUser OutroAtleta, ScheduledWorkout DoTreinador);

    /// <summary>Atleta com treinador ativo e um treino prescrito pelo treinador (futuro).</summary>
    private async Task<Cenario> CenarioAsync()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var r = await Com(s => s.CriarAsync(coach.Id, new RascunhoTreino(atleta.Id, Futuro, Conteudo with { Nome = "Do treinador" })));
        Assert.True(r.Ok, string.Join("; ", r.Erros));
        await LimparNotificacoesAsync(atleta.Id, coach.Id);
        return new Cenario(atleta, coach, outro, r.Valor!);
    }

    private async Task<ScheduledWorkout> CriarProprioAsync(Guid atletaId, DateOnly? data = null)
    {
        var r = await Com(s => s.CriarAsync(atletaId, new RascunhoTreino(atletaId, data ?? Futuro, Conteudo, null, "Nota minha")));
        Assert.True(r.Ok, string.Join("; ", r.Erros));
        return r.Valor!;
    }

    private Task LimparNotificacoesAsync(params Guid[] ids) =>
        app.WithDbAsync(db => db.Notifications.Where(n => ids.Contains(n.UserId)).ExecuteDeleteAsync());

    private Task<int> NotificacoesAsync(params Guid[] ids) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().Notifications.CountAsync(n => ids.Contains(n.UserId)));

    private Task<ScheduledWorkout> LerAsync(Guid id) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.Id == id));

    [Fact]
    public async Task Atleta_CriaEditaRemarcaDuplicaExclui_OProprioTreino_SemNotificarNinguem()
    {
        var c = await CenarioAsync();

        var proprio = await CriarProprioAsync(c.Atleta.Id);
        Assert.Equal(c.Atleta.Id, proprio.CoachId);
        Assert.True(proprio.CriadoPeloAtleta);
        Assert.Null(proprio.AssignmentBatchId);

        Assert.NotNull(await Com(s => s.ObterParaEdicaoAsync(c.Atleta.Id, proprio.Id)));

        var editado = await Com(s => s.CustomizarAsync(c.Atleta.Id, proprio.Id, Conteudo with { Nome = "Rodagem editada" }, "outra nota"));
        Assert.True(editado.Ok, string.Join("; ", editado.Erros));
        Assert.False(editado.Valor!.Customizado); // sem modelo/lote/plano de origem

        var remarcado = await Com(s => s.RemarcarAsync(c.Atleta.Id, proprio.Id, Futuro.AddDays(1)));
        Assert.True(remarcado.Ok);

        var copia = await Com(s => s.DuplicarAsync(c.Atleta.Id, proprio.Id, Futuro.AddDays(2)));
        Assert.True(copia.Ok);
        Assert.True(copia.Valor!.CriadoPeloAtleta);
        Assert.Equal(c.Atleta.Id, copia.Valor.AthleteId);

        var lido = await LerAsync(proprio.Id);
        Assert.Equal("Rodagem editada", lido.Nome);
        Assert.Equal(Futuro.AddDays(1), lido.Data);

        // Listagem: Proprio = true só nos treinos do próprio atleta.
        var lista = await Com(s => s.ListarDoAtletaAsync(c.Atleta.Id, c.Atleta.Id, Futuro, Futuro.AddDays(2)));
        Assert.NotNull(lista);
        Assert.True(lista!.Single(t => t.Treino.Id == proprio.Id).Proprio);
        Assert.False(lista.Single(t => t.Treino.Id == c.DoTreinador.Id).Proprio);

        Assert.True((await Com(s => s.ExcluirAsync(c.Atleta.Id, proprio.Id))).Ok);
        Assert.True((await Com(s => s.ExcluirAsync(c.Atleta.Id, copia.Valor.Id))).Ok);
        await app.WithDbAsync(async db => Assert.False(await db.ScheduledWorkouts.AnyAsync(w => w.Id == proprio.Id || w.Id == copia.Valor.Id)));

        // Criar/alterar/remarcar/duplicar/excluir treino próprio: nenhuma notificação (nem ao atleta, nem ao treinador).
        Assert.Equal(0, await NotificacoesAsync(c.Atleta.Id, c.Coach.Id));
    }

    [Fact]
    public async Task TreinoProprio_NaoAceitaModeloNemPlano()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var comModelo = await Com(s => s.CriarAsync(atleta.Id, new RascunhoTreino(atleta.Id, Futuro, Conteudo, TemplateId: Guid.NewGuid())));
        Assert.Equal(ResultadoStatus.NaoEncontrado, comModelo.Status);
        var comPlano = await Com(s => s.CriarAsync(atleta.Id, new RascunhoTreino(atleta.Id, Futuro, Conteudo, PlanAssignmentId: Guid.NewGuid())));
        Assert.Equal(ResultadoStatus.NaoEncontrado, comPlano.Status);
    }

    [Fact]
    public async Task Atleta_NaoAlteraTreinoDoTreinador()
    {
        var c = await CenarioAsync();
        var id = c.DoTreinador.Id;

        Assert.Null(await Com(s => s.ObterParaEdicaoAsync(c.Atleta.Id, id)));
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.CustomizarAsync(c.Atleta.Id, id, Conteudo with { Nome = "Mexi" }, null))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.RemarcarAsync(c.Atleta.Id, id, Futuro.AddDays(3)))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.DuplicarAsync(c.Atleta.Id, id, Futuro.AddDays(3)))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.ExcluirAsync(c.Atleta.Id, id))).Status);

        await app.WithScopeAsync(async sp =>
        {
            var access = sp.GetRequiredService<ICoachingAccess>();
            Assert.False(await access.CanEditWorkoutAsync(c.Atleta.Id, c.DoTreinador));
            Assert.True(await access.CanViewWorkoutDetailsAsync(c.Atleta.Id, c.DoTreinador)); // ver/registrar continuam
            Assert.True(access.CanRegisterExecution(c.Atleta.Id, c.DoTreinador));
        });

        var lido = await LerAsync(id);
        Assert.Equal("Do treinador", lido.Nome);
        Assert.Equal(Futuro, lido.Data);
        Assert.Equal(c.Coach.Id, lido.CoachId);
        await app.WithDbAsync(async db => Assert.Equal(1, await db.ScheduledWorkouts.CountAsync(w => w.AthleteId == c.Atleta.Id)));
    }

    [Fact]
    public async Task OutroAtleta_NaoAlteraNemCriaNoCalendarioAlheio()
    {
        var c = await CenarioAsync();
        var proprio = await CriarProprioAsync(c.Atleta.Id);
        var outro = c.OutroAtleta.Id;

        Assert.Null(await Com(s => s.ObterParaEdicaoAsync(outro, proprio.Id)));
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.CustomizarAsync(outro, proprio.Id, Conteudo with { Nome = "Mexi" }, null))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.RemarcarAsync(outro, proprio.Id, Futuro.AddDays(3)))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.DuplicarAsync(outro, proprio.Id, Futuro.AddDays(3)))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.ExcluirAsync(outro, proprio.Id))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.CriarAsync(outro, new RascunhoTreino(c.Atleta.Id, Futuro, Conteudo)))).Status);
        Assert.Null(await Com(s => s.ListarDoAtletaAsync(outro, c.Atleta.Id, Futuro, Futuro)));

        await app.WithScopeAsync(async sp =>
        {
            var access = sp.GetRequiredService<ICoachingAccess>();
            Assert.False(access.CanCreateOwnWorkout(outro, c.Atleta.Id));
            Assert.False(await access.CanViewWorkoutSummaryAsync(outro, proprio));
            Assert.False(await access.CanViewWorkoutDetailsAsync(outro, proprio));
        });
        Assert.Equal("Rodagem leve", (await LerAsync(proprio.Id)).Nome);
    }

    [Fact]
    public async Task TreinadorAtivo_SoVeResumoDoTreinoProprio_ENaoAltera()
    {
        var c = await CenarioAsync();
        var proprio = await CriarProprioAsync(c.Atleta.Id);
        var coach = c.Coach.Id;

        await app.WithScopeAsync(async sp =>
        {
            var access = sp.GetRequiredService<ICoachingAccess>();
            Assert.True(await access.CanViewWorkoutSummaryAsync(coach, proprio));
            Assert.False(await access.CanViewWorkoutDetailsAsync(coach, proprio));
            Assert.False(await access.CanEditWorkoutAsync(coach, proprio));
            Assert.False(await access.CanCommentAsync(coach, proprio));
            Assert.False(access.CanCreateOwnWorkout(coach, c.Atleta.Id));
        });

        Assert.Null(await Com(s => s.ObterParaEdicaoAsync(coach, proprio.Id)));
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.CustomizarAsync(coach, proprio.Id, Conteudo with { Nome = "Mexi" }, null))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.RemarcarAsync(coach, proprio.Id, Futuro.AddDays(3)))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.DuplicarAsync(coach, proprio.Id, Futuro.AddDays(3)))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.ExcluirAsync(coach, proprio.Id))).Status);

        // O treinador vê o treino próprio no calendário do aluno, mas não como "seu".
        var lista = await Com(s => s.ListarDoAtletaAsync(coach, c.Atleta.Id, Futuro, Futuro));
        Assert.False(lista!.Single(t => t.Treino.Id == proprio.Id).Proprio);

        // Detalhe (execução, fotos, conversa) e comentário do treinador: 404.
        await app.WithScopeAsync(async sp =>
        {
            var fb = sp.GetRequiredService<WorkoutFeedbackService>();
            Assert.Null(await fb.LoadAsync(coach, proprio.Id));
            Assert.True((await fb.AddCommentAsync(coach, proprio.Id, "Oi")).NotFound);
        });
        Assert.Equal("Rodagem leve", (await LerAsync(proprio.Id)).Nome);
    }

    [Fact]
    public async Task NinguemAvalia_TreinoProprio_EJaRegistradoNaoMuda()
    {
        var c = await CenarioAsync();
        var proprio = await CriarProprioAsync(c.Atleta.Id, Datas.Hoje().AddDays(-1));

        var reg = await app.WithScopeAsync(sp => sp.GetRequiredService<ExecutionService>().RegisterAsync(c.Atleta.Id, proprio.Id,
            new ExecutionInput { DuracaoSeg = 1800, Rpe = 4, Sensacao = 4 }));
        Assert.True(reg.Ok, string.Join("; ", reg.Erros.Values));
        var registrado = await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().ScheduledWorkouts.AsNoTracking()
            .Include(w => w.Execution).SingleAsync(w => w.Id == proprio.Id));
        Assert.NotEqual(WorkoutStatus.Planned, registrado.Status);

        await app.WithScopeAsync(async sp =>
        {
            var access = sp.GetRequiredService<ICoachingAccess>();
            Assert.False(await access.CanReviewAsync(c.Atleta.Id, registrado));
            Assert.False(await access.CanReviewAsync(c.Coach.Id, registrado));
            var fb = sp.GetRequiredService<WorkoutFeedbackService>();
            Assert.True((await fb.SaveReviewAsync(c.Atleta.Id, proprio.Id, 5, "auto-avaliação")).NotFound);
            Assert.True((await fb.SaveReviewAsync(c.Coach.Id, proprio.Id, 5, null)).NotFound);
        });
        await app.WithDbAsync(async db => Assert.False(await db.CoachReviews.AnyAsync(r => r.ScheduledWorkoutId == proprio.Id)));

        // Já registrado: nem o atleta altera ou exclui.
        Assert.Equal(ResultadoStatus.Invalido, (await Com(s => s.CustomizarAsync(c.Atleta.Id, proprio.Id, Conteudo with { Nome = "Mexi" }, null))).Status);
        Assert.Equal(ResultadoStatus.Invalido, (await Com(s => s.RemarcarAsync(c.Atleta.Id, proprio.Id, Futuro))).Status);
        Assert.Equal(ResultadoStatus.Invalido, (await Com(s => s.ExcluirAsync(c.Atleta.Id, proprio.Id))).Status);
        var lido = await LerAsync(proprio.Id);
        Assert.Equal("Rodagem leve", lido.Nome);
        Assert.Equal(Datas.Hoje().AddDays(-1), lido.Data);
    }

    [Fact]
    public async Task RegistrarEComentar_TreinoProprio_NaoNotificaNinguem_EConversaNaoViraDoTreinador()
    {
        var c = await CenarioAsync();
        var proprio = await CriarProprioAsync(c.Atleta.Id, Datas.Hoje());

        await app.WithScopeAsync(async sp =>
        {
            var r = await sp.GetRequiredService<ExecutionService>().RegisterAsync(c.Atleta.Id, proprio.Id,
                new ExecutionInput { DuracaoSeg = 1800, Rpe = 4, Sensacao = 4 });
            Assert.True(r.Ok);
            Assert.True((await sp.GetRequiredService<WorkoutFeedbackService>().AddCommentAsync(c.Atleta.Id, proprio.Id, "Anotação minha")).Ok);
        });
        Assert.Equal(0, await NotificacoesAsync(c.Atleta.Id, c.Coach.Id));

        await app.WithScopeAsync(async sp =>
        {
            var d = await sp.GetRequiredService<WorkoutFeedbackService>().LoadAsync(c.Atleta.Id, proprio.Id);
            Assert.NotNull(d);
            Assert.Equal(FeedbackUi.TreinoProprio, d!.TreinadorNome);
            Assert.False(d.PodeAvaliar);
            Assert.False(Assert.Single(d.Comentarios).DoTreinador);

            var (_, recentes) = await sp.GetRequiredService<RegisterListService>().ListAsync(c.Atleta.Id);
            Assert.Equal(FeedbackUi.TreinoProprio, recentes.Single(i => i.Id == proprio.Id).TreinadorNome);
        });
    }

    [Fact]
    public async Task Lembrete_DeTreinoProprio_NaoCitaTreinador()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var data = new DateOnly(2040, 1, 1).AddDays(Random.Shared.Next(0, 3000));
        await CriarProprioAsync(atleta.Id, data);

        await app.WithScopeAsync(sp => sp.GetRequiredService<TrainingReminderJob>().RunAsync(data));

        await app.WithDbAsync(async db =>
        {
            var l = await db.Notifications.SingleAsync(n => n.UserId == atleta.Id && n.Tipo == NotificationTypes.LembreteTreino);
            Assert.Equal("Rodagem leve. Bora!", l.Mensagem);
        });
    }

    [Theory]
    [InlineData(new[] { Roles.Athlete }, true, true)]
    [InlineData(new[] { Roles.Athlete }, false, false)]
    [InlineData(new[] { Roles.Coach }, true, false)]
    [InlineData(new[] { Roles.Athlete, Roles.Coach }, true, true)]
    public async Task AuthorizationService_CreateOwnWorkout(string[] papeis, bool paraSiMesmo, bool esperado)
    {
        var usuario = await app.CriarUsuarioAsync(papeis);
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, usuario.Id.ToString()) };
        claims.AddRange(papeis.Select(p => new Claim(ClaimTypes.Role, p)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Teste"));

        var r = await app.WithScopeAsync(sp => sp.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(principal, new AthleteResource(paraSiMesmo ? usuario.Id : outro.Id), AthleteOperations.CreateOwnWorkout));
        Assert.Equal(esperado, r.Succeeded);
    }

    [Fact]
    public async Task Privacidade_ExportaMarcaTreinoProprio_EExclusaoDoAtletaNaoAnonimiza()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var proprio = await CriarProprioAsync(atleta.Id);

        var json = await app.WithScopeAsync(async sp =>
        {
            var ms = new MemoryStream();
            await sp.GetRequiredService<IPrivacyService>().ExportAsync(atleta.Id, ms);
            using var zip = new ZipArchive(new MemoryStream(ms.ToArray()), ZipArchiveMode.Read);
            using var reader = new StreamReader(zip.GetEntry(PrivacyService.ArquivoDados)!.Open(), Encoding.UTF8);
            return await reader.ReadToEndAsync();
        });
        Assert.Contains(proprio.Id.ToString(), json);
        using (var doc = JsonDocument.Parse(json))
        {
            var treino = doc.RootElement.GetProperty("treinos").EnumerateArray().Single();
            Assert.True(treino.GetProperty("cadastradoPorMim").GetBoolean());
            Assert.False(treino.TryGetProperty("treinador", out _)); // nulo → omitido
            // Não vira "prescrição" de treinador no export.
            Assert.Equal(0, doc.RootElement.GetProperty("treinador").GetProperty("treinosPrescritos").GetArrayLength());
        }

        var resultado = await app.WithScopeAsync(sp => sp.GetRequiredService<IPrivacyService>().DeleteAccountAsync(atleta.Id));
        Assert.False(resultado.Anonimizado); // treino próprio não segura a conta (CoachId == o próprio usuário)
        await app.WithDbAsync(async db =>
        {
            Assert.False(await db.Users.AnyAsync(u => u.Id == atleta.Id));
            Assert.False(await db.ScheduledWorkouts.AnyAsync(w => w.Id == proprio.Id));
        });
    }
}
