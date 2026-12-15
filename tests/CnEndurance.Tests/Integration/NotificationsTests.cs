using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CnEndurance.Tests.Integration;

/// <summary>Push falso: registra os envios e simula inscrições expiradas (410).</summary>
public sealed class FakePushSender : IPushSender
{
    public ConcurrentBag<(Guid InscricaoId, string Endpoint, string Payload)> Enviados { get; } = [];
    public HashSet<string> EndpointsExpirados { get; } = [];
    public bool Habilitado { get; set; } = true;

    public Task<PushResultado> SendAsync(PushSubscription inscricao, string payloadJson, CancellationToken ct = default)
    {
        if (EndpointsExpirados.Contains(inscricao.Endpoint)) return Task.FromResult(PushResultado.Expirado);
        Enviados.Add((inscricao.Id, inscricao.Endpoint, payloadJson));
        return Task.FromResult(PushResultado.Enviado);
    }
}

[Collection(AppCollection.Name)]
public partial class NotificationsTests(AppFixture app)
{
    private static string Endpoint() => $"https://push.example.test/{Guid.NewGuid():N}";

    private Task<T> ComServicoAsync<T>(FakePushSender push, Func<NotificationService, AppDbContext, Task<T>> acao) =>
        app.WithScopeAsync(sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            return acao(new NotificationService(db, push, NullLogger<NotificationService>.Instance), db);
        });

    [Fact]
    public async Task Notify_GravaNotificacao_EEnviaPushParaCadaAparelho_RemovendoExpirados()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete);
        var ativo1 = Endpoint();
        var ativo2 = Endpoint();
        var expirado = Endpoint();
        await app.WithDbAsync(async db =>
        {
            foreach (var e in new[] { ativo1, ativo2, expirado })
                db.PushSubscriptions.Add(new PushSubscription { UserId = user.Id, Endpoint = e, P256dh = "p", Auth = "a" });
            await db.SaveChangesAsync();
        });
        var push = new FakePushSender();
        push.EndpointsExpirados.Add(expirado);

        var n = await ComServicoAsync(push, (svc, _) =>
            svc.NotifyAsync(user.Id, NotificationTypes.NovoTreino, "Treino novo", "Intervalado na quinta", "/calendario"));

        await app.WithDbAsync(async db =>
        {
            var gravada = await db.Notifications.SingleAsync(x => x.Id == n.Id);
            Assert.Equal(user.Id, gravada.UserId);
            Assert.Equal(NotificationTypes.NovoTreino, gravada.Tipo);
            Assert.Null(gravada.LidaEm);

            var restantes = await db.PushSubscriptions.Where(s => s.UserId == user.Id).Select(s => s.Endpoint).ToListAsync();
            Assert.DoesNotContain(expirado, restantes);
            Assert.Equal(2, restantes.Count);
        });
        Assert.Equal(2, push.Enviados.Count);
        Assert.All(push.Enviados, e => Assert.Contains("\"url\":\"/calendario\"", e.Payload));
        Assert.Contains(push.Enviados, e => e.Endpoint == ativo1);
        Assert.Contains(push.Enviados, e => e.Endpoint == ativo2);
    }

    [Fact]
    public async Task Notify_SemVapid_GravaMesmoAssim()
    {
        var user = await app.CriarUsuarioAsync(Roles.Coach);
        var push = new FakePushSender { Habilitado = false };
        await ComServicoAsync(push, async (svc, _) =>
        {
            await svc.NotifyManyAsync([user.Id, user.Id], NotificationTypes.AlertaCarga, "Alerta", "Dor relatada");
            return true;
        });

        await app.WithDbAsync(async db =>
            Assert.Equal(1, await db.Notifications.CountAsync(n => n.UserId == user.Id && n.Tipo == NotificationTypes.AlertaCarga)));
        Assert.Empty(push.Enviados);
    }

    [Fact]
    public async Task Central_ListaContaEMarcaLidas_SoDoProprioUsuario()
    {
        var dono = await app.CriarUsuarioAsync(Roles.Athlete);
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);
        var push = new FakePushSender();
        var n1 = await ComServicoAsync(push, (svc, _) => svc.NotifyAsync(dono.Id, NotificationTypes.Comentario, "Recado secreto do treinador", "msg", "/calendario"));
        var n2 = await ComServicoAsync(push, (svc, _) => svc.NotifyAsync(dono.Id, NotificationTypes.Avaliacao, "Avaliação", "5 estrelas"));

        var donoClient = await app.LoginAsync(dono.Email!);
        var html = await donoClient.GetStringAsync("/notificacoes");
        Assert.Contains("Recado secreto do treinador", html);
        Assert.Contains(">2<", await donoClient.GetStringAsync("/notificacoes?handler=Contador"));

        // Outro usuário: não vê nem consegue marcar/abrir as notificações do dono (404).
        var outroClient = await app.LoginAsync(outro.Email!);
        Assert.DoesNotContain("Recado secreto do treinador", await outroClient.GetStringAsync("/notificacoes"));
        var abrir = await outroClient.PostFormAsync($"/notificacoes?handler=Abrir&id={n1.Id}", []);
        Assert.Equal(HttpStatusCode.NotFound, abrir.StatusCode);
        var lida = await outroClient.PostFormAsync($"/notificacoes?handler=Lida&id={n1.Id}", []);
        Assert.Equal(HttpStatusCode.NotFound, lida.StatusCode);
        await app.WithDbAsync(async db => Assert.Null((await db.Notifications.SingleAsync(x => x.Id == n1.Id)).LidaEm));

        // Dono abre: marca como lida e vai para a URL.
        var resp = await donoClient.PostFormAsync($"/notificacoes?handler=Abrir&id={n1.Id}", []);
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/calendario", resp.Headers.Location!.OriginalString);
        Assert.Contains(">1<", await donoClient.GetStringAsync("/notificacoes?handler=Contador"));

        // Marcar todas.
        await donoClient.PostFormAsync("/notificacoes?handler=Todas", []);
        await app.WithDbAsync(async db => Assert.Equal(0, await db.Notifications.CountAsync(n => n.UserId == dono.Id && n.LidaEm == null)));
        _ = n2;
    }

    [Fact]
    public async Task Push_SalvaERemoveInscricaoDoUsuarioLogado()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(user.Email!);
        var token = await TokenAsync(client);
        var endpoint = $"https://fcm.googleapis.com/fcm/send/{Guid.NewGuid():N}";
        var corpo = new { endpoint, keys = new { p256dh = "BPublicaDoNavegador", auth = "segredo" } };

        // Endpoint fora dos serviços de push conhecidos (SSRF): rejeitado e nada gravado.
        foreach (var ruim in new[] { "https://intranet.local/admin", "https://fcm.googleapis.com.evil.test/x", "http://fcm.googleapis.com/x",
                     "https://fcm.googleapis.com:8443/x", "https://169.254.169.254/latest" })
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/notificacoes/push")
            { Content = JsonContent.Create(new { endpoint = ruim, keys = new { p256dh = "p", auth = "a" } }) };
            req.Headers.Add("RequestVerificationToken", token);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(req)).StatusCode);
            await app.WithDbAsync(async db => Assert.False(await db.PushSubscriptions.AnyAsync(s => s.Endpoint == ruim)));
        }

        using (var req = new HttpRequestMessage(HttpMethod.Post, "/notificacoes/push") { Content = JsonContent.Create(corpo) })
        {
            req.Headers.Add("RequestVerificationToken", token);
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(req)).StatusCode);
        }
        await app.WithDbAsync(async db =>
        {
            var sub = await db.PushSubscriptions.SingleAsync(s => s.Endpoint == endpoint);
            Assert.Equal(user.Id, sub.UserId);
            Assert.Equal("segredo", sub.Auth);
        });

        // Sem antiforgery: rejeitado.
        var semToken = await client.PostAsync("/notificacoes/push", JsonContent.Create(corpo));
        Assert.Equal(HttpStatusCode.BadRequest, semToken.StatusCode);

        using (var req = new HttpRequestMessage(HttpMethod.Post, "/notificacoes/push?handler=Remover") { Content = JsonContent.Create(corpo) })
        {
            req.Headers.Add("RequestVerificationToken", token);
            Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(req)).StatusCode);
        }
        await app.WithDbAsync(async db => Assert.False(await db.PushSubscriptions.AnyAsync(s => s.Endpoint == endpoint)));
    }

    [Fact]
    public async Task Notificacoes_ExigemLogin()
    {
        var anonimo = app.CreateBrowser();
        var resp = await anonimo.GetAsync("/notificacoes");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Contains("/Account/Login", resp.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Lembrete_NotificaAtletaComTreinoPlanejadoAmanha_UmaVezSo()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var semTreino = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var data = new DateOnly(2031, 1, 1).AddDays(Random.Shared.Next(0, 3000));
        await app.WithDbAsync(async db =>
        {
            db.ScheduledWorkouts.Add(new ScheduledWorkout { AthleteId = atleta.Id, CoachId = coach.Id, Data = data, Nome = "Intervalado 6×800", Tipo = TipoTreino.Intervalado });
            db.ScheduledWorkouts.Add(new ScheduledWorkout { AthleteId = atleta.Id, CoachId = coach.Id, Data = data, Ordem = 1, Nome = "Já feito", Tipo = TipoTreino.Rodagem, Status = WorkoutStatus.Completed });
            db.ScheduledWorkouts.Add(new ScheduledWorkout { AthleteId = semTreino.Id, CoachId = coach.Id, Data = data.AddDays(1), Nome = "Outro dia", Tipo = TipoTreino.Rodagem });
            await db.SaveChangesAsync();
        });

        await app.WithScopeAsync(sp => sp.GetRequiredService<TrainingReminderJob>().RunAsync(data));
        await app.WithScopeAsync(sp => sp.GetRequiredService<TrainingReminderJob>().RunAsync(data)); // idempotente

        await app.WithDbAsync(async db =>
        {
            var lembretes = await db.Notifications.Where(n => n.UserId == atleta.Id && n.Tipo == NotificationTypes.LembreteTreino).ToListAsync();
            var l = Assert.Single(lembretes);
            Assert.Contains("Intervalado 6×800", l.Mensagem);
            Assert.DoesNotContain("Já feito", l.Mensagem);
            Assert.Equal(TrainingReminderJob.UrlDoDia(data), l.Url);
            Assert.False(await db.Notifications.AnyAsync(n => n.UserId == semTreino.Id));
            Assert.False(await db.Notifications.AnyAsync(n => n.UserId == coach.Id));
        });
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/notificacoes");
        return WebUtility.HtmlDecode(MetaToken().Match(html).Groups[1].Value);
    }

    [GeneratedRegex("name=\"request-verification-token\" content=\"([^\"]+)\"")]
    private static partial Regex MetaToken();
}
