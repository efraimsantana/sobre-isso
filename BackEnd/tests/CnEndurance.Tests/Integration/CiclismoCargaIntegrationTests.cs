using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Load;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Carga com treinos de ciclismo: volume em horas, alerta por tempo, resumo da tela Hoje e autorização.</summary>
[Collection(AppCollection.Name)]
public class CiclismoCargaIntegrationTests(AppFixture app)
{
    /// <summary>Pedal prescrito por tempo, com execução quando <paramref name="realSeg"/> é informado.</summary>
    private Task CriarPedalAsync(Guid athleteId, Guid coachId, DateOnly data, int planSeg, int? realSeg = null, int realM = 0) =>
        app.WithDbAsync(async db =>
        {
            var w = new ScheduledWorkout
            {
                AthleteId = athleteId, CoachId = coachId, Data = data, Nome = "Endurance no rolo",
                Modalidade = Modalidade.Ciclismo, Tipo = TipoTreino.Endurance,
                Status = realSeg is null ? WorkoutStatus.Planned : WorkoutStatus.Completed,
                Estrutura = new EstruturaTreino
                {
                    Indoor = true,
                    Passos = [new() { Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = planSeg }, Alvo = new() { Tipo = TipoAlvo.ZonaFc, Valor = "Z2" } }],
                },
            };
            db.ScheduledWorkouts.Add(w);
            if (realSeg is int seg)
                db.WorkoutExecutions.Add(new WorkoutExecution
                {
                    ScheduledWorkoutId = w.Id, DistanciaRealM = realM, DuracaoRealSeg = seg, Rpe = 5, Sensacao = 4,
                    CargaSrpe = WorkoutExecution.CalcularCargaSrpe(5, seg),
                });
            await db.SaveChangesAsync();
        });

    private async Task<(ApplicationUser Atleta, ApplicationUser Coach)> CenarioAsync()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coach.Id, atleta.Id);
        return (atleta, coach);
    }

    private static async Task<string> HtmlAsync(HttpClient client, string url)
    {
        var resp = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task TelasDeCarga_MostramCiclismoEmHoras_EKmSoInformativo()
    {
        var (atleta, coach) = await CenarioAsync();
        var hoje = await app.HojeAsync();
        await CriarPedalAsync(atleta.Id, coach.Id, hoje, 14400, 11400, 82000);

        // Só há ciclismo: a tela já abre nele.
        var cliente = await app.LoginAsync(atleta.Email!);
        var progresso = await HtmlAsync(cliente, LoadRoutes.MeuProgresso);
        Assert.Contains("Volume de ciclismo (h)", progresso);
        Assert.Contains("3:10 h", progresso);
        Assert.Contains("de 4:00 h", progresso);
        Assert.Contains("82,0 km", progresso);
        Assert.Contains("planejado 4:00 h, realizado 3:10 h", progresso);
        Assert.Contains("?semanas=8&modalidade=Ciclismo", progresso); // trocar o período mantém a modalidade

        // Em corrida os km de bike não aparecem.
        var corrida = await HtmlAsync(cliente, LoadRoutes.MeuProgresso + "?modalidade=Corrida");
        Assert.Contains("Volume de corrida (km)", corrida);
        Assert.DoesNotContain("82,0 km", corrida);

        var clienteCoach = await app.LoginAsync(coach.Email!);
        var carga = await HtmlAsync(clienteCoach, LoadRoutes.CargaDoAtleta(atleta.Id) + "?modalidade=Ciclismo");
        Assert.Contains("Volume de ciclismo (h)", carga);
        Assert.Contains("planejado 4:00 h, realizado 3:10 h", carga);
    }

    [Fact]
    public async Task CargaDeCiclismo_TreinadorSemVinculo_404()
    {
        var (atleta, coach) = await CenarioAsync();
        await CriarPedalAsync(atleta.Id, coach.Id, await app.HojeAsync(), 3600, 3600, 30000);
        var url = LoadRoutes.CargaDoAtleta(atleta.Id) + "?modalidade=Ciclismo";

        var semVinculo = await app.CriarUsuarioAsync(Roles.Coach);
        var pendente = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(pendente.Id, atleta.Id, CoachingStatus.Pending);
        foreach (var intruso in new[] { semVinculo, pendente })
        {
            var client = await app.LoginAsync(intruso.Email!);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
        }
    }

    [Fact]
    public async Task Alerta_AumentoDeTempoDePedal_UmaVezPorSemana()
    {
        var (atleta, coach) = await CenarioAsync();
        var segunda = LoadCalculator.InicioSemana(await app.HojeAsync());
        for (var s = 1; s <= 3; s++)
            await CriarPedalAsync(atleta.Id, coach.Id, segunda.AddDays(-7 * s), 7200, 7200, 60000);
        await CriarPedalAsync(atleta.Id, coach.Id, segunda, 10800, 10800, 60000); // +50% de tempo, mesmos km

        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<ILoadAlertService>();
            var volume = Assert.Single(await svc.RecalculateAsync(atleta.Id), a => a.Tipo == LoadAlertTipo.AumentoBruscoVolume);
            Assert.Contains("Volume de ciclismo", volume.Detalhe);
            Assert.Contains("50%", volume.Detalhe);
            Assert.Empty(await svc.RecalculateAsync(atleta.Id));
        });
    }

    [Fact]
    public async Task Hoje_ResumoDaSemana_SeparaCorridaDeCiclismo()
    {
        var (atleta, coach) = await CenarioAsync();
        var hoje = await app.HojeAsync();
        var corrida = await app.CriarTreinoAsync(atleta.Id, coach.Id, hoje, distanciaPlanejadaM: 10000);
        await app.ExecutarDiretoAsync(corrida.Id, 8000, 2400);
        await CriarPedalAsync(atleta.Id, coach.Id, hoje, 14400, 11400, 82000);

        var html = await HtmlAsync(await app.LoginAsync(atleta.Email!), "/hoje");
        Assert.Contains("2 de 2 treinos", html);
        Assert.Contains("Corrida 8/10 km · Ciclismo 3:10/4:00", html);
    }
}
