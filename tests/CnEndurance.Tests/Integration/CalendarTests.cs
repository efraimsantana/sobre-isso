using System.Net;
using System.Text.Json;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Feedback;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Tests.Integration;

/// <summary>Calendário: endpoint de eventos com autorização (§5, §9), resumo para outros treinadores, remarcar só pelo dono, Hoje.</summary>
[Collection(AppCollection.Name)]
public class CalendarTests(AppFixture app)
{
    private static readonly DateOnly Dia = new(2027, 5, 12); // quarta

    private static string Eventos(Guid atleta, DateOnly de, DateOnly ate) =>
        $"/calendario?handler=Eventos&atleta={atleta}&start={de:yyyy-MM-dd}T00:00:00-03:00&end={ate:yyyy-MM-dd}T00:00:00-03:00";

    private static async Task<JsonElement[]> EventosAsync(HttpClient c, Guid atleta)
    {
        var r = await c.GetAsync(Eventos(atleta, Dia.AddDays(-10), Dia.AddDays(10)));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.EnumerateArray().ToArray();
    }

    private sealed record Cenario(ApplicationUser CoachA, ApplicationUser CoachB, ApplicationUser Atleta, ScheduledWorkout TreinoA, ScheduledWorkout TreinoB);

    /// <summary>Atleta com dois treinadores ativos; treino de A (com nota e execução) e de B no mesmo dia.</summary>
    private async Task<Cenario> CenarioAsync()
    {
        var coachA = await app.CriarUsuarioAsync(Roles.Coach);
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coachA.Id, atleta.Id);
        await app.VincularAsync(coachB.Id, atleta.Id);
        var treinoA = await app.CriarTreinoAsync(atleta.Id, coachA.Id, Dia, nome: "Segredo do A", tipo: TipoTreino.Intervalado);
        await app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.SingleAsync(x => x.Id == treinoA.Id);
            w.NotaDoTreinador = "nota-secreta-do-A";
            await db.SaveChangesAsync();
        });
        var treinoB = await app.CriarTreinoAsync(atleta.Id, coachB.Id, Dia, nome: "Fortalecimento do B", tipo: TipoTreino.Fortalecimento);
        return new Cenario(coachA, coachB, atleta, treinoA, treinoB);
    }

    [Fact]
    public async Task Atleta_VeOsSeus_ComNomeCorDoTreinadorEConflito_E_NaoVeOutroAtleta()
    {
        var c = await CenarioAsync();
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(c.Atleta.Email!);

        var eventos = await EventosAsync(client, c.Atleta.Id);
        var a = eventos.Single(e => e.GetProperty("id").GetString() == c.TreinoA.Id.ToString());
        Assert.Equal("Segredo do A", a.GetProperty("title").GetString());
        Assert.False(a.GetProperty("startEditable").GetBoolean()); // atleta não remarca
        var props = a.GetProperty("extendedProps");
        Assert.True(props.GetProperty("conflito").GetBoolean());
        Assert.Equal(c.CoachA.Nome, props.GetProperty("treinador").GetString());
        Assert.False(props.GetProperty("resumo").GetBoolean());

        // Sem ?atleta= também é o próprio calendário.
        var r0 = await client.GetAsync($"/calendario?handler=Eventos&start={Dia.AddDays(-1):yyyy-MM-dd}&end={Dia.AddDays(1):yyyy-MM-dd}");
        Assert.Contains("Segredo do A", await r0.Content.ReadAsStringAsync());

        // Atleta A não vê o calendário do atleta B.
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Eventos(outro.Id, Dia, Dia.AddDays(1)))).StatusCode);
        var clientOutro = await app.LoginAsync(outro.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await clientOutro.GetAsync(Eventos(c.Atleta.Id, Dia, Dia.AddDays(1)))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientOutro.GetAsync($"/calendario?handler=Detalhe&id={c.TreinoA.Id}")).StatusCode);

        // Detalhe do atleta: nota do treinador; treino futuro ainda não pode ser registrado.
        var detalhe = await (await client.GetAsync($"/calendario?handler=Detalhe&id={c.TreinoA.Id}")).Content.ReadAsStringAsync();
        Assert.Contains("nota-secreta-do-A", detalhe);
        Assert.DoesNotContain(FeedbackRoutes.RegistrarTreino(c.TreinoA.Id), detalhe);
        Assert.DoesNotContain("/editar", detalhe);
    }

    [Fact]
    public async Task TreinadorSemVinculo_Recebe404()
    {
        var c = await CenarioAsync();
        var estranho = await app.CriarUsuarioAsync(Roles.Coach);
        var encerrado = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(encerrado.Id, c.Atleta.Id, CoachingStatus.Ended);

        foreach (var coach in new[] { estranho, encerrado })
        {
            var client = await app.LoginAsync(coach.Email!);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Eventos(c.Atleta.Id, Dia, Dia.AddDays(1)))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/calendario?atleta={c.Atleta.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/atletas/{c.Atleta.Id}/calendario")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/calendario?handler=Detalhe&id={c.TreinoA.Id}")).StatusCode);
        }
    }

    [Fact]
    public async Task OutroTreinador_RecebeSoResumo_SemNomeNotaOuExecucao()
    {
        var c = await CenarioAsync();
        await app.ExecutarDiretoAsync(c.TreinoA.Id, 8000, 2400, rpe: 7);

        var clientB = await app.LoginAsync(c.CoachB.Email!);
        var json = await (await clientB.GetAsync(Eventos(c.Atleta.Id, Dia.AddDays(-1), Dia.AddDays(1)))).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Segredo do A", json);
        Assert.DoesNotContain("nota-secreta", json);
        Assert.DoesNotContain("execucao", json, StringComparison.OrdinalIgnoreCase);

        var eventos = JsonDocument.Parse(json).RootElement.EnumerateArray().ToArray();
        var a = eventos.Single(e => e.GetProperty("id").GetString() == c.TreinoA.Id.ToString());
        Assert.Equal("Intervalado", a.GetProperty("title").GetString());
        Assert.False(a.GetProperty("startEditable").GetBoolean());
        Assert.True(a.GetProperty("extendedProps").GetProperty("resumo").GetBoolean());
        Assert.Equal("Concluído", a.GetProperty("extendedProps").GetProperty("status").GetString());
        var b = eventos.Single(e => e.GetProperty("id").GetString() == c.TreinoB.Id.ToString());
        Assert.Equal("Fortalecimento do B", b.GetProperty("title").GetString());
        Assert.True(b.GetProperty("startEditable").GetBoolean());
        Assert.True(b.GetProperty("extendedProps").GetProperty("conflito").GetBoolean());

        // Detalhe do treino do A visto pelo B: resumo, sem nota, sem link de execução nem de edição.
        var detalhe = await clientB.GetAsync($"/calendario?handler=Detalhe&id={c.TreinoA.Id}");
        Assert.Equal(HttpStatusCode.OK, detalhe.StatusCode);
        var html = await detalhe.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Segredo do A", html);
        Assert.DoesNotContain("nota-secreta", html);
        Assert.DoesNotContain(FeedbackRoutes.Detalhe(c.TreinoA.Id), html);
        Assert.DoesNotContain($"/treinos/{c.TreinoA.Id}/editar", html);

        // O treinador A (que prescreveu) vê o nome, a nota e o link da execução.
        var clientA = await app.LoginAsync(c.CoachA.Email!);
        var htmlA = await (await clientA.GetAsync($"/calendario?handler=Detalhe&id={c.TreinoA.Id}")).Content.ReadAsStringAsync();
        Assert.Contains("Segredo do A", htmlA);
        Assert.Contains("nota-secreta-do-A", htmlA);
        Assert.Contains(FeedbackRoutes.Detalhe(c.TreinoA.Id), htmlA);
    }

    [Fact]
    public async Task Remarcar_SoOTreinadorQuePrescreveu()
    {
        var c = await CenarioAsync();
        var novaData = Dia.AddDays(2);
        var campos = () => new Dictionary<string, string> { ["workoutId"] = c.TreinoA.Id.ToString(), ["data"] = novaData.ToString("yyyy-MM-dd") };

        var clientB = await app.LoginAsync(c.CoachB.Email!);
        var rB = await clientB.PostHandlerAsync("/calendario", "Remarcar", campos());
        Assert.Equal(HttpStatusCode.NotFound, rB.StatusCode);

        var clientAtleta = await app.LoginAsync(c.Atleta.Email!);
        var rAtleta = await clientAtleta.PostHandlerAsync("/calendario", "Remarcar", campos());
        Assert.Equal(HttpStatusCode.NotFound, rAtleta.StatusCode);

        await app.WithDbAsync(async db => Assert.Equal(Dia, (await db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.Id == c.TreinoA.Id)).Data));

        var clientA = await app.LoginAsync(c.CoachA.Email!);
        var rA = await clientA.PostHandlerAsync("/calendario", "Remarcar", campos());
        Assert.Equal(HttpStatusCode.OK, rA.StatusCode);
        var j = JsonDocument.Parse(await rA.Content.ReadAsStringAsync()).RootElement;
        Assert.True(j.GetProperty("ok").GetBoolean());
        await app.WithDbAsync(async db => Assert.Equal(novaData, (await db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.Id == c.TreinoA.Id)).Data));

        // Já registrado → não remarca (erro, sem mudar a data).
        await app.ExecutarDiretoAsync(c.TreinoA.Id, 8000, 2400);
        var rReg = await clientA.PostHandlerAsync("/calendario", "Remarcar", new() { ["workoutId"] = c.TreinoA.Id.ToString(), ["data"] = Dia.ToString("yyyy-MM-dd") });
        Assert.False(JsonDocument.Parse(await rReg.Content.ReadAsStringAsync()).RootElement.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task ProvaAparece_NoCalendario_DoAtletaEDoTreinador()
    {
        var c = await CenarioAsync();
        await app.WithDbAsync(async db =>
        {
            db.AthleteGoals.Add(new AthleteGoal { AthleteId = c.Atleta.Id, CriadoPorId = c.Atleta.Id, Nome = "Meia do Rio", Data = Dia.AddDays(3), DistanciaM = 21097, Prioridade = GoalPrioridade.A });
            await db.SaveChangesAsync();
        });
        foreach (var u in new[] { c.Atleta, c.CoachB })
        {
            var client = await app.LoginAsync(u.Email!);
            var eventos = await EventosAsync(client, c.Atleta.Id);
            var prova = eventos.Single(e => e.GetProperty("extendedProps").GetProperty("kind").GetString() == "prova");
            Assert.Contains("Meia do Rio", prova.GetProperty("title").GetString());
            Assert.Contains("cn-fc-prova", prova.GetProperty("classNames").EnumerateArray().Select(x => x.GetString()));
        }
    }

    [Fact]
    public async Task Paginas_Calendario_E_Hoje()
    {
        var c = await CenarioAsync();
        var clientA = await app.LoginAsync(c.CoachA.Email!);
        var pagina = await clientA.GetAsync($"/calendario?atleta={c.Atleta.Id}&data=2027-05-12");
        Assert.Equal(HttpStatusCode.OK, pagina.StatusCode);
        var html = await pagina.Content.ReadAsStringAsync();
        Assert.Contains("data-data=\"2027-05-12\"", html);
        Assert.Contains("fullcalendar/index.global", html);

        var redirect = await clientA.GetAsync($"/atletas/{c.Atleta.Id}/calendario?data=2027-05-12");
        Assert.Equal(HttpStatusCode.Redirect, redirect.StatusCode);
        Assert.Equal($"/calendario?atleta={c.Atleta.Id}&data=2027-05-12", redirect.Headers.Location!.OriginalString);

        // Treinador sem atleta escolhido: lista para escolher.
        Assert.Contains(c.Atleta.Nome, await (await clientA.GetAsync("/calendario")).Content.ReadAsStringAsync());

        // Painel do treinador (/hoje no modo treinador): treino executado aguardando avaliação.
        await app.ExecutarDiretoAsync(c.TreinoA.Id, 8000, 2400);
        var painel = await (await clientA.GetAsync("/hoje")).Content.ReadAsStringAsync();
        Assert.Contains("Painel", painel);
        Assert.Contains(FeedbackRoutes.Detalhe(c.TreinoA.Id), painel);

        // Hoje do atleta: treino de hoje com botão Registrar.
        var deHoje = await app.CriarTreinoAsync(c.Atleta.Id, c.CoachA.Id, CnEndurance.Web.Features.Prescription.Datas.Hoje(), nome: "Treino de hoje XYZ");
        var clientAtleta = await app.LoginAsync(c.Atleta.Email!);
        var htmlHoje = await (await clientAtleta.GetAsync("/hoje")).Content.ReadAsStringAsync();
        Assert.Contains("Treino de hoje XYZ", htmlHoje);
        Assert.Contains(FeedbackRoutes.RegistrarTreino(deHoje.Id), htmlHoje);
    }
}
