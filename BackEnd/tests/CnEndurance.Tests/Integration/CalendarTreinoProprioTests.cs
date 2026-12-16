using System.Net;
using System.Text.Json;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Features.Prescription;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>
/// Calendário e Hoje com treinos que o atleta cadastrou para si (CoachId == AthleteId): o atleta arrasta/duplica/exclui
/// os próprios e nunca os do treinador; o treinador vê o treino próprio do atleta só em resumo, sem alterar.
/// </summary>
[Collection(AppCollection.Name)]
public class CalendarTreinoProprioTests(AppFixture app)
{
    private static readonly DateOnly Dia = new(2027, 6, 16); // quarta

    private static string Eventos(Guid atleta) =>
        $"/calendario?handler=Eventos&atleta={atleta}&start={Dia.AddDays(-10):yyyy-MM-dd}T00:00:00-03:00&end={Dia.AddDays(10):yyyy-MM-dd}T00:00:00-03:00";

    private static async Task<JsonElement[]> EventosAsync(HttpClient c, Guid atleta)
    {
        var r = await c.GetAsync(Eventos(atleta));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.EnumerateArray().ToArray();
    }

    private static JsonElement Evento(JsonElement[] eventos, Guid id) =>
        eventos.Single(e => e.GetProperty("id").GetString() == id.ToString());

    private static Dictionary<string, string> Campos(Guid workoutId, DateOnly? data = null)
    {
        var d = new Dictionary<string, string> { ["workoutId"] = workoutId.ToString() };
        if (data is DateOnly x) d["data"] = x.ToString("yyyy-MM-dd");
        return d;
    }

    private Task<DateOnly> DataDoTreinoAsync(Guid id) =>
        app.WithScopeAsync(async sp => (await sp.GetRequiredService<AppDbContext>().ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.Id == id)).Data);

    private sealed record Cenario(ApplicationUser Coach, ApplicationUser Atleta, ScheduledWorkout DoTreinador, ScheduledWorkout Proprio);

    /// <summary>Atleta com treinador ativo; no mesmo dia, um treino do treinador e um que o atleta cadastrou para si.</summary>
    private async Task<Cenario> CenarioAsync()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var doTreinador = await app.CriarTreinoAsync(atleta.Id, coach.Id, Dia, nome: "Intervalado do treinador", tipo: TipoTreino.Intervalado);
        var proprio = await app.CriarTreinoAsync(atleta.Id, atleta.Id, Dia, nome: "Trote-secreto-do-atleta", tipo: TipoTreino.Rodagem);
        await app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.SingleAsync(x => x.Id == proprio.Id);
            w.NotaDoTreinador = "nota-propria-do-atleta";
            await db.SaveChangesAsync();
        });
        return new Cenario(coach, atleta, doTreinador, proprio);
    }

    [Fact]
    public async Task Atleta_ArrastaSoOsProprios_E_TreinoProprioNaoGeraConflito()
    {
        var c = await CenarioAsync();
        var client = await app.LoginAsync(c.Atleta.Email!);
        var eventos = await EventosAsync(client, c.Atleta.Id);

        var proprio = Evento(eventos, c.Proprio.Id);
        Assert.True(proprio.GetProperty("startEditable").GetBoolean());
        Assert.Equal("Trote-secreto-do-atleta", proprio.GetProperty("title").GetString());
        var pp = proprio.GetProperty("extendedProps");
        Assert.True(pp.GetProperty("proprio").GetBoolean());
        Assert.True(pp.GetProperty("doAtleta").GetBoolean());
        Assert.Equal("Você", pp.GetProperty("treinador").GetString());
        Assert.False(pp.GetProperty("conflito").GetBoolean());

        var doTreinador = Evento(eventos, c.DoTreinador.Id);
        Assert.False(doTreinador.GetProperty("startEditable").GetBoolean());
        var pt = doTreinador.GetProperty("extendedProps");
        Assert.False(pt.GetProperty("proprio").GetBoolean());
        Assert.Equal(c.Coach.Nome, pt.GetProperty("treinador").GetString());
        Assert.False(pt.GetProperty("conflito").GetBoolean()); // um treinador só: treino próprio não conta

        // Treino próprio já registrado não é mais arrastável.
        await app.ExecutarDiretoAsync(c.Proprio.Id, 5000, 1800);
        Assert.False(Evento(await EventosAsync(client, c.Atleta.Id), c.Proprio.Id).GetProperty("startEditable").GetBoolean());
    }

    [Fact]
    public async Task Atleta_RemarcaDuplicaExcluiOProprio_E_TreinoDoTreinadorDa404()
    {
        var c = await CenarioAsync();
        var client = await app.LoginAsync(c.Atleta.Email!);
        var novaData = Dia.AddDays(1);

        // Treino do treinador: o atleta não remarca, não duplica e não exclui.
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostHandlerAsync("/calendario", "Remarcar", Campos(c.DoTreinador.Id, novaData))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostHandlerAsync("/calendario", "Duplicar", Campos(c.DoTreinador.Id, novaData))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostHandlerAsync("/calendario", "Excluir", Campos(c.DoTreinador.Id))).StatusCode);
        Assert.Equal(Dia, await DataDoTreinoAsync(c.DoTreinador.Id));

        // Treino próprio: remarca.
        var r = await client.PostHandlerAsync("/calendario", "Remarcar", Campos(c.Proprio.Id, novaData));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True(JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(novaData, await DataDoTreinoAsync(c.Proprio.Id));

        // Duplica: a cópia também é treino próprio.
        var copiaData = Dia.AddDays(7);
        var dup = await client.PostHandlerAsync("/calendario", "Duplicar", Campos(c.Proprio.Id, copiaData));
        Assert.Equal(HttpStatusCode.Redirect, dup.StatusCode);
        Assert.Equal($"/calendario?data={copiaData:yyyy-MM-dd}", dup.Headers.Location!.OriginalString);
        await app.WithDbAsync(async db =>
        {
            var copia = await db.ScheduledWorkouts.AsNoTracking()
                .SingleAsync(w => w.AthleteId == c.Atleta.Id && w.Data == copiaData && w.Nome == "Trote-secreto-do-atleta");
            Assert.Equal(c.Atleta.Id, copia.CoachId);
        });

        // Exclui.
        var exc = await client.PostHandlerAsync("/calendario", "Excluir", Campos(c.Proprio.Id));
        Assert.Equal(HttpStatusCode.Redirect, exc.StatusCode);
        await app.WithDbAsync(async db => Assert.False(await db.ScheduledWorkouts.AnyAsync(w => w.Id == c.Proprio.Id)));
    }

    [Fact]
    public async Task Treinador_NaoAlteraTreinoProprioDoAtleta_E_VeSoResumo()
    {
        var c = await CenarioAsync();
        var client = await app.LoginAsync(c.Coach.Email!);
        var novaData = Dia.AddDays(2);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostHandlerAsync("/calendario", "Remarcar", Campos(c.Proprio.Id, novaData))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostHandlerAsync("/calendario", "Duplicar", Campos(c.Proprio.Id, novaData))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostHandlerAsync("/calendario", "Excluir", Campos(c.Proprio.Id))).StatusCode);
        Assert.Equal(Dia, await DataDoTreinoAsync(c.Proprio.Id));

        // Eventos: resumo (título = tipo), rotulado como do atleta, não editável e sem conflito.
        var resp = await client.GetAsync(Eventos(c.Atleta.Id));
        var json = await resp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Trote-secreto-do-atleta", json);
        Assert.DoesNotContain("nota-propria", json);
        var eventos = JsonDocument.Parse(json).RootElement.EnumerateArray().ToArray();
        var proprio = Evento(eventos, c.Proprio.Id);
        Assert.Equal("Rodagem", proprio.GetProperty("title").GetString());
        Assert.False(proprio.GetProperty("startEditable").GetBoolean());
        var props = proprio.GetProperty("extendedProps");
        Assert.True(props.GetProperty("resumo").GetBoolean());
        Assert.True(props.GetProperty("doAtleta").GetBoolean());
        Assert.False(props.GetProperty("proprio").GetBoolean());
        Assert.False(props.GetProperty("conflito").GetBoolean());
        Assert.Contains(c.Atleta.Nome, props.GetProperty("treinador").GetString());

        var doTreinador = Evento(eventos, c.DoTreinador.Id);
        Assert.True(doTreinador.GetProperty("startEditable").GetBoolean());
        Assert.False(doTreinador.GetProperty("extendedProps").GetProperty("conflito").GetBoolean());

        // Detalhe: resumo, sem nome, nota, estrutura nem ações.
        var detalhe = await client.GetAsync($"/calendario?handler=Detalhe&id={c.Proprio.Id}");
        Assert.Equal(HttpStatusCode.OK, detalhe.StatusCode);
        var html = await detalhe.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Trote-secreto-do-atleta", html);
        Assert.DoesNotContain("nota-propria", html);
        Assert.DoesNotContain("Z2", html);
        Assert.DoesNotContain("handler=Duplicar", html);
        Assert.DoesNotContain("handler=Excluir", html);
        Assert.DoesNotContain("/editar", html);

        // Treinador sem vínculo nem vê o resumo.
        var estranho = await app.CriarUsuarioAsync(Roles.Coach);
        var clientEstranho = await app.LoginAsync(estranho.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await clientEstranho.GetAsync($"/calendario?handler=Detalhe&id={c.Proprio.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientEstranho.PostHandlerAsync("/calendario", "Excluir", Campos(c.Proprio.Id))).StatusCode);
    }

    [Fact]
    public async Task DetalheDoAtleta_AcoesSoNoTreinoProprio()
    {
        var c = await CenarioAsync();
        var client = await app.LoginAsync(c.Atleta.Email!);

        var htmlProprio = await (await client.GetAsync($"/calendario?handler=Detalhe&id={c.Proprio.Id}")).Content.ReadAsStringAsync();
        Assert.Contains("nota-propria-do-atleta", htmlProprio);
        Assert.Contains(MeusTreinosRoutes.Editar(c.Proprio.Id), htmlProprio);
        Assert.Contains("handler=Duplicar", htmlProprio);
        Assert.Contains("handler=Excluir", htmlProprio);

        var htmlTreinador = await (await client.GetAsync($"/calendario?handler=Detalhe&id={c.DoTreinador.Id}")).Content.ReadAsStringAsync();
        Assert.Contains("Intervalado do treinador", htmlTreinador);
        Assert.DoesNotContain("/editar", htmlTreinador);
        Assert.DoesNotContain("handler=Duplicar", htmlTreinador);
        Assert.DoesNotContain("handler=Excluir", htmlTreinador);

        // Página do calendário do atleta: clique no dia e "+ Treino" levam ao cadastro de treino próprio.
        var pagina = await (await client.GetAsync($"/calendario?data={Dia:yyyy-MM-dd}")).Content.ReadAsStringAsync();
        Assert.Contains($"data-novo=\"{MeusTreinosRoutes.Novo()}\"", pagina);
        Assert.Contains(MeusTreinosRoutes.Novo(Dia), pagina);
    }

    [Fact]
    public async Task Hoje_DoAtleta_AdicionarEEditarProprio_E_PainelIgnoraTreinoProprio()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var hoje = Datas.Hoje();
        var proprio = await app.CriarTreinoAsync(atleta.Id, atleta.Id, hoje, nome: "Proprio de hoje QWE");
        var doTreinador = await app.CriarTreinoAsync(atleta.Id, coach.Id, hoje, nome: "Do treinador hoje QWE");

        var client = await app.LoginAsync(atleta.Email!);
        var html = await (await client.GetAsync("/hoje")).Content.ReadAsStringAsync();
        Assert.Contains("Proprio de hoje QWE", html);
        Assert.Contains(MeusTreinosRoutes.Novo(hoje), html);
        Assert.Contains($"href=\"{MeusTreinosRoutes.Lista}\"", html);
        Assert.Contains(MeusTreinosRoutes.Editar(proprio.Id), html);
        Assert.DoesNotContain(MeusTreinosRoutes.Editar(doTreinador.Id), html);
        Assert.Contains(FeedbackRoutes.RegistrarTreino(proprio.Id), html);

        // Painel do treinador: treino próprio executado não aparece em "aguardando avaliação".
        await app.ExecutarDiretoAsync(proprio.Id, 5000, 1800);
        await app.ExecutarDiretoAsync(doTreinador.Id, 8000, 2400);
        var clientCoach = await app.LoginAsync(coach.Email!);
        var painel = await (await clientCoach.GetAsync("/hoje")).Content.ReadAsStringAsync();
        Assert.Contains(FeedbackRoutes.Detalhe(doTreinador.Id), painel);
        Assert.DoesNotContain(FeedbackRoutes.Detalhe(proprio.Id), painel);
        Assert.DoesNotContain("Proprio de hoje QWE", painel);
    }
}
