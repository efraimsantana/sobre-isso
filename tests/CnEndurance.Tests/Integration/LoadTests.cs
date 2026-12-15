using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Features.Load;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Carga (sRPE/volume) e alertas (§4.7 c) com banco real + páginas e autorização.</summary>
[Collection(AppCollection.Name)]
public class LoadTests(AppFixture app)
{
    private async Task<(ApplicationUser Atleta, ApplicationUser CoachA, ApplicationUser CoachB, ApplicationUser Pendente)> CenarioAsync()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coachA = await app.CriarUsuarioAsync(Roles.Coach);
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        var pendente = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coachA.Id, atleta.Id);
        await app.VincularAsync(coachB.Id, atleta.Id);
        await app.VincularAsync(pendente.Id, atleta.Id, CoachingStatus.Pending);
        return (atleta, coachA, coachB, pendente);
    }

    private Task<List<LoadAlert>> AlertasAsync(Guid athleteId) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<CnEndurance.Web.Data.AppDbContext>().LoadAlerts.AsNoTracking()
            .Where(a => a.AthleteId == athleteId).ToListAsync());

    [Fact]
    public async Task DorRelatada_AlertaImediato_ParaTodosOsTreinadoresAtivos()
    {
        var (atleta, coachA, coachB, pendente) = await CenarioAsync();
        var treino = await app.CriarTreinoAsync(atleta.Id, coachA.Id, await app.HojeAsync(), nome: "Longão 18 km", tipo: TipoTreino.Longao);

        await app.WithScopeAsync(async sp =>
        {
            var r = await sp.GetRequiredService<ExecutionService>().RegisterAsync(atleta.Id, treino.Id, new ExecutionInput
            {
                DuracaoSeg = 6000, DistanciaM = 18000, Rpe = 7, Sensacao = 2, TeveDor = true, DorLocal = "Joelho direito", DorIntensidade = 6,
            });
            Assert.True(r.Ok);
        });

        var alertas = (await AlertasAsync(atleta.Id)).Where(a => a.Tipo == LoadAlertTipo.DorRelatada).ToList();
        Assert.Equal(new[] { coachA.Id, coachB.Id }.Order(), alertas.Select(a => a.CoachId).Order());
        Assert.DoesNotContain(alertas, a => a.CoachId == pendente.Id);
        Assert.All(alertas, a => Assert.Contains("Joelho direito", a.Detalhe));

        // Editar o mesmo registro não duplica o alerta.
        await app.WithScopeAsync(sp => sp.GetRequiredService<ExecutionService>().RegisterAsync(atleta.Id, treino.Id, new ExecutionInput
        {
            DuracaoSeg = 6000, Rpe = 8, Sensacao = 2, TeveDor = true, DorLocal = "Joelho direito", DorIntensidade = 6,
        }));
        Assert.Equal(2, (await AlertasAsync(atleta.Id)).Count(a => a.Tipo == LoadAlertTipo.DorRelatada));
    }

    [Fact]
    public async Task TresTreinosSeguidosNaoRealizados_GeraAlertaUmaVez()
    {
        var (atleta, coachA, coachB, _) = await CenarioAsync();
        var hoje = await app.HojeAsync();
        await app.CriarTreinoAsync(atleta.Id, coachA.Id, hoje.AddDays(-6), WorkoutStatus.Completed);
        await app.CriarTreinoAsync(atleta.Id, coachA.Id, hoje.AddDays(-5), WorkoutStatus.Skipped);
        await app.CriarTreinoAsync(atleta.Id, coachB.Id, hoje.AddDays(-3), WorkoutStatus.Planned); // passou sem registro
        await app.CriarTreinoAsync(atleta.Id, coachA.Id, hoje.AddDays(-1), WorkoutStatus.Skipped);

        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<ILoadAlertService>();
            var criados = await svc.RecalculateAsync(atleta.Id);
            Assert.Equal(2, criados.Count(a => a.Tipo == LoadAlertTipo.SequenciaNaoRealizados));
            Assert.Empty(await svc.RecalculateAsync(atleta.Id)); // recálculo diário não repete
        });
    }

    [Fact]
    public async Task AumentoBrusco_DeVolumeECarga_SobreTodosOsTreinadores()
    {
        var (atleta, coachA, coachB, _) = await CenarioAsync();
        var segunda = LoadCalculator.InicioSemana(await app.HojeAsync());
        // 3 semanas anteriores: 20 km/semana, 2 h, RPE 5 → sRPE 600 por semana (treinos dos dois treinadores).
        for (var s = 1; s <= 3; s++)
        {
            var t1 = await app.CriarTreinoAsync(atleta.Id, coachA.Id, segunda.AddDays(-7 * s), distanciaPlanejadaM: 10000);
            var t2 = await app.CriarTreinoAsync(atleta.Id, coachB.Id, segunda.AddDays(-7 * s + 2), distanciaPlanejadaM: 10000);
            await app.ExecutarDiretoAsync(t1.Id, 10000, 3600);
            await app.ExecutarDiretoAsync(t2.Id, 10000, 3600);
        }
        // Semana atual: 30 km (+50%) e sRPE 900.
        var atual = await app.CriarTreinoAsync(atleta.Id, coachA.Id, segunda, distanciaPlanejadaM: 30000);
        await app.ExecutarDiretoAsync(atual.Id, 30000, 10800);

        await app.WithScopeAsync(async sp =>
        {
            var semanas = await sp.GetRequiredService<ILoadService>().WeeklyAsync(atleta.Id, 4);
            Assert.Equal([600, 600, 600, 900], semanas.Select(x => x.CargaSrpe));
            Assert.Equal(30000, semanas[^1].VolumeReal(Modalidade.Corrida));
            Assert.Equal(30000, semanas[^1].VolumePlanejado(Modalidade.Corrida));

            var criados = await sp.GetRequiredService<ILoadAlertService>().RecalculateAsync(atleta.Id);
            Assert.Equal(2, criados.Count(a => a.Tipo == LoadAlertTipo.AumentoBruscoVolume));
            Assert.Equal(2, criados.Count(a => a.Tipo == LoadAlertTipo.AumentoBruscoCarga));
            Assert.Contains(criados, a => a.Detalhe.Contains("50%"));
        });
    }

    [Fact]
    public async Task Alertas_PainelEResolucao_SoDoProprioTreinadorComVinculoAtivo()
    {
        var (atleta, coachA, coachB, _) = await CenarioAsync();
        var treino = await app.CriarTreinoAsync(atleta.Id, coachA.Id, await app.HojeAsync());
        await app.ExecutarDiretoAsync(treino.Id, 5000, 1800, dor: true);
        await app.WithScopeAsync(sp => sp.GetRequiredService<ILoadAlertService>().OnExecutionRegisteredAsync(treino.Id));

        var alertaA = (await AlertasAsync(atleta.Id)).Single(a => a.CoachId == coachA.Id);
        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<ILoadAlertService>();
            Assert.Contains(await svc.OpenForCoachAsync(coachA.Id), a => a.Id == alertaA.Id);
            Assert.Equal(1, await svc.CountOpenForCoachAsync(coachA.Id));
            Assert.False(await svc.ResolveAsync(coachB.Id, alertaA.Id)); // alerta de outro treinador
        });

        // Pela página (htmx): resolver remove o cartão.
        var clientA = await app.LoginAsync(coachA.Email!);
        var pagina = await clientA.GetStringAsync(LoadRoutes.Alertas);
        Assert.Contains($"alerta-{alertaA.Id}", pagina);
        var token = await clientA.AntiforgeryTokenAsync(LoadRoutes.Alertas);
        var req = new HttpRequestMessage(HttpMethod.Post, $"{LoadRoutes.Alertas}?handler=Resolver&alertId={alertaA.Id}");
        req.Headers.Add("HX-Request", "true");
        req.Headers.Add("RequestVerificationToken", token);
        var resp = await clientA.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("", await resp.Content.ReadAsStringAsync());
        await app.WithScopeAsync(async sp => Assert.Empty(await sp.GetRequiredService<ILoadAlertService>().OpenForCoachAsync(coachA.Id)));

        // Vínculo encerrado: alerta some do painel do treinador B e ele não resolve mais.
        var alertaB = (await AlertasAsync(atleta.Id)).Single(a => a.CoachId == coachB.Id);
        await app.WithDbAsync(async db =>
        {
            var rel = await db.CoachingRelationships.SingleAsync(r => r.CoachId == coachB.Id && r.AthleteId == atleta.Id);
            rel.Status = CoachingStatus.Ended;
            await db.SaveChangesAsync();
        });
        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<ILoadAlertService>();
            Assert.Empty(await svc.OpenForCoachAsync(coachB.Id));
            Assert.False(await svc.ResolveAsync(coachB.Id, alertaB.Id));
            Assert.Empty(await svc.HistoryAsync(coachB.Id, atleta.Id));
        });
    }

    [Fact]
    public async Task Paginas_MeuProgresso_ECargaDoAtleta_ComAutorizacao()
    {
        var (atleta, coachA, _, pendente) = await CenarioAsync();
        var treino = await app.CriarTreinoAsync(atleta.Id, coachA.Id, await app.HojeAsync());
        await app.ExecutarDiretoAsync(treino.Id, 8000, 2400, rpe: 6); // sRPE 240

        var clientAtleta = await app.LoginAsync(atleta.Email!);
        var progresso = await clientAtleta.GetAsync(LoadRoutes.MeuProgresso);
        Assert.Equal(HttpStatusCode.OK, progresso.StatusCode);
        var html = WebUtility.HtmlDecode(await progresso.Content.ReadAsStringAsync());
        Assert.Contains("<svg", html);
        Assert.Contains("8,0 km", html);
        Assert.Contains("240", html);

        var clientCoach = await app.LoginAsync(coachA.Email!);
        Assert.Equal(HttpStatusCode.OK, (await clientCoach.GetAsync(LoadRoutes.CargaDoAtleta(atleta.Id))).StatusCode);

        // Treinador com solicitação pendente, sem vínculo, ou de outro atleta: 404.
        var clientPendente = await app.LoginAsync(pendente.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await clientPendente.GetAsync(LoadRoutes.CargaDoAtleta(atleta.Id))).StatusCode);
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);
        Assert.Equal(HttpStatusCode.NotFound, (await clientCoach.GetAsync(LoadRoutes.CargaDoAtleta(outro.Id))).StatusCode);

        // Atleta não abre a página de treinador (papel errado → acesso negado).
        var negado = await clientAtleta.GetAsync(LoadRoutes.CargaDoAtleta(atleta.Id));
        Assert.NotEqual(HttpStatusCode.OK, negado.StatusCode);
    }
}
