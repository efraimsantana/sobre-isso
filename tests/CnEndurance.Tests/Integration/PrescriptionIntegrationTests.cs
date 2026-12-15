using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Features.Prescription;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Integração da prescrição com Notifications, Coaching e Feedback.</summary>
[Collection(AppCollection.Name)]
public class PrescriptionIntegrationTests(AppFixture app)
{
    private static readonly EstruturaTreino Tiros = new()
    {
        Passos = [new() { Tipo = TipoPasso.Tiro, Duracao = new() { Tipo = TipoDuracao.Distancia, Valor = 800 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z4" } }],
    };

    private Task<T> Com<T>(Func<IPrescriptionService, Task<T>> f) => app.WithScopeAsync(sp => f(sp.GetRequiredService<IPrescriptionService>()));

    private Task<List<Notification>> NotificacoesAsync(Guid userId) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().Notifications.AsNoTracking()
            .Where(n => n.UserId == userId).OrderBy(n => n.CriadoEm).ToListAsync());

    [Fact]
    public async Task Notificacoes_UmaPorAtletaPorEnvio_EAlteracaoRemocaoDeTreinoFuturo()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var a1 = await app.CriarUsuarioAsync(Roles.Athlete);
        var a2 = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, a1.Id);
        await app.VincularAsync(coach.Id, a2.Id);
        var modelo = (await app.WithScopeAsync(sp => sp.GetRequiredService<ICatalogService>()
            .CriarAsync(coach.Id, new TemplateInput("6×800", TipoTreino.Intervalado, null, Tiros, [])))).Valor!;
        var amanha = Datas.Hoje().AddDays(1);

        var envio = await Com(s => s.EnviarAsync(coach.Id, new PedidoEnvio(modelo.Id, [a1.Id, a2.Id], [], [amanha, amanha.AddDays(2), amanha.AddDays(4)])));
        Assert.True(envio.Ok);

        var n1 = Assert.Single(await NotificacoesAsync(a1.Id));
        Assert.Equal(NotificationTypes.NovoTreino, n1.Tipo);
        Assert.Contains("3 treinos", n1.Mensagem);
        Assert.Contains(coach.Nome, n1.Mensagem);
        Assert.Equal($"/calendario?data={Datas.Iso(amanha)}", n1.Url);
        Assert.Single(await NotificacoesAsync(a2.Id));
        Assert.Empty(await NotificacoesAsync(coach.Id));

        var treino = await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().ScheduledWorkouts.AsNoTracking()
            .FirstAsync(w => w.AssignmentBatchId == envio.Valor!.Id && w.AthleteId == a1.Id));
        Assert.True((await Com(s => s.RemarcarAsync(coach.Id, treino.Id, amanha.AddDays(1)))).Ok);
        Assert.Contains(await NotificacoesAsync(a1.Id), n => n.Titulo == "Treino alterado");

        Assert.True((await Com(s => s.DesfazerLoteAsync(coach.Id, envio.Valor!.Id))).Ok);
        var removidos = (await NotificacoesAsync(a1.Id)).Last();
        Assert.Equal("Treinos removidos", removidos.Titulo);

        // Treino no passado: alteração/remoção não incomodam o atleta.
        var passado = (await Com(s => s.CriarAsync(coach.Id, new RascunhoTreino(a2.Id, Datas.Hoje().AddDays(-3), ConteudoTreino.De(modelo))))).Valor!;
        var antes = (await NotificacoesAsync(a2.Id)).Count;
        Assert.True((await Com(s => s.ExcluirAsync(coach.Id, passado.Id))).Ok);
        Assert.Equal(antes, (await NotificacoesAsync(a2.Id)).Count);
    }

    [Fact]
    public async Task Ui_LinksDaFichaEPerfil_ExecucaoNaLista_EEstruturaNoFeedback()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        await app.WithDbAsync(async db =>
        {
            db.AthleteZones.Add(new AthleteZones { AthleteId = atleta.Id, PaceLimiarSegKm = 270 });
            await db.SaveChangesAsync();
        });
        var dia = Datas.Hoje().AddDays(-1);
        var treino = (await Com(s => s.CriarAsync(coach.Id, new RascunhoTreino(atleta.Id, dia, new ConteudoTreino("Tiros Z4", TipoTreino.Intervalado, null, Tiros))))).Valor!;
        await app.WithDbAsync(async db =>
        {
            db.WorkoutExecutions.Add(new WorkoutExecution { ScheduledWorkoutId = treino.Id, ConcluidoEm = DateTime.UtcNow, Rpe = 7, Sensacao = 4 });
            (await db.ScheduledWorkouts.SingleAsync(w => w.Id == treino.Id)).Status = WorkoutStatus.Completed;
            await db.SaveChangesAsync();
        });

        var client = await app.LoginAsync(coach.Email!);
        var ficha = await (await client.GetAsync($"/atletas/{atleta.Id}")).Content.ReadAsStringAsync();
        foreach (var link in new[] { $"/atletas/{atleta.Id}/treinos", $"/atletas/{atleta.Id}/zonas", $"/atletas/{atleta.Id}/carga", $"/enviar?atleta={atleta.Id}",
                     $"/atletas/{atleta.Id}/calendario", $"/provas?atleta={atleta.Id}" })
            Assert.Contains($"href=\"{link}\"", ficha);
        var lista = await (await client.GetAsync("/atletas")).Content.ReadAsStringAsync();
        Assert.Contains("href=\"/catalogo\"", lista);
        Assert.Contains("href=\"/enviar\"", lista);
        Assert.Contains($"href=\"/atletas/{atleta.Id}/treinos\"", lista);
        var perfil = await (await client.GetAsync("/perfil")).Content.ReadAsStringAsync();
        Assert.Contains("href=\"/catalogo\"", perfil);
        Assert.Contains("href=\"/zonas/modelo\"", perfil);

        var treinos = await (await client.GetAsync($"/atletas/{atleta.Id}/treinos?de={Datas.Iso(Datas.InicioDaSemana(dia))}")).Content.ReadAsStringAsync();
        Assert.Contains($"href=\"{FeedbackRoutes.Detalhe(treino.Id)}\"", treinos);

        var detalhe = await client.GetAsync(FeedbackRoutes.Detalhe(treino.Id));
        Assert.Equal(HttpStatusCode.OK, detalhe.StatusCode);
        Assert.Contains("4:27–4:44/km", WebUtility.HtmlDecode(await detalhe.Content.ReadAsStringAsync()));

        var atletaClient = await app.LoginAsync(atleta.Email!);
        Assert.Contains("href=\"/zonas\"", await (await atletaClient.GetAsync("/perfil")).Content.ReadAsStringAsync());
    }
}
