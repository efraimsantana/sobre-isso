using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Tests.Integration;

/// <summary>Registro e detalhe de treino de ciclismo (docs/PLANO-CICLISMO.md §5) + acesso indevido.</summary>
[Collection(AppCollection.Name)]
public class FeedbackCiclismoTests(AppFixture app)
{
    private sealed record Cenario(ApplicationUser Atleta, ApplicationUser Coach, Guid TreinoId);

    private async Task<Cenario> CenarioAsync(UnidadeDistancia unidadeAtleta = UnidadeDistancia.Km)
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coach.Id, atleta.Id);
        var hoje = await app.HojeAsync();
        var treino = new ScheduledWorkout
        {
            AthleteId = atleta.Id, CoachId = coach.Id, Data = hoje, Nome = "Endurance " + Guid.NewGuid().ToString("N")[..8],
            Modalidade = Modalidade.Ciclismo, Tipo = TipoTreino.Endurance,
            Estrutura = new EstruturaTreino
            {
                Passos = [new() { Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 7200 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z2" } }],
            },
        };
        await app.WithDbAsync(async db =>
        {
            (await db.Users.SingleAsync(u => u.Id == atleta.Id)).UnidadeDistancia = unidadeAtleta;
            db.ScheduledWorkouts.Add(treino);
            await db.SaveChangesAsync();
        });
        return new Cenario(atleta, coach, treino.Id);
    }

    private static Dictionary<string, string> Form(string distancia, string elevacao) => new()
    {
        ["Input.Resultado"] = "Concluido",
        ["Input.Distancia"] = distancia,
        ["Input.Tempo"] = "2:00:00",
        ["Input.FcMedia"] = "138",
        ["Input.Rpe"] = "4",
        ["Input.Sensacao"] = "4",
        ["Input.TeveDor"] = "false",
        ["Input.Metricas[potenciaMedia]"] = "210",
        ["Input.Metricas[potenciaNormalizada]"] = "225",
        ["Input.Metricas[cadenciaMedia]"] = "88",
        ["Input.Metricas[elevacaoGanhoM]"] = elevacao,
    };

    private static async Task<string> HtmlAsync(HttpClient client, string url) => WebUtility.HtmlDecode(await client.GetStringAsync(url));

    private Task<WorkoutExecution> ExecucaoAsync(Guid treinoId) =>
        app.WithScopeAsync(async sp =>
        {
            var db = (CnEndurance.Web.Data.AppDbContext)sp.GetService(typeof(CnEndurance.Web.Data.AppDbContext))!;
            return await db.WorkoutExecutions.AsNoTracking().SingleAsync(e => e.ScheduledWorkoutId == treinoId);
        });

    [Fact]
    public async Task Atleta_RegistraEmKm_TreinadorVeMetricasEVelocidade()
    {
        var c = await CenarioAsync();
        var atleta = await app.LoginAsync(c.Atleta.Email!);

        var pagina = await HtmlAsync(atleta, FeedbackRoutes.RegistrarTreino(c.TreinoId));
        Assert.Contains("Velocidade média", pagina);
        Assert.DoesNotContain("Pace médio", pagina);
        Assert.Contains("Potência normalizada (W)", pagina);
        Assert.Contains("Ganho de elevação (m)", pagina);

        var resp = await atleta.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.TreinoId), Form("60", "850"));
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        var e = await ExecucaoAsync(c.TreinoId);
        Assert.Equal(60000, e.DistanciaRealM);
        Assert.Equal(120, e.PaceMedioSegKm);
        Assert.Equal(4 * 120, e.CargaSrpe);
        Assert.Equal(210, e.MetricasEspecificas["potenciaMedia"]);
        Assert.Equal(225, e.MetricasEspecificas["potenciaNormalizada"]);
        Assert.Equal(88, e.MetricasEspecificas["cadenciaMedia"]);
        Assert.Equal(850, e.MetricasEspecificas["elevacaoGanhoM"]);

        var detalhe = await HtmlAsync(await app.LoginAsync(c.Coach.Email!), FeedbackRoutes.Detalhe(c.TreinoId));
        Assert.Contains("Velocidade média", detalhe);
        Assert.DoesNotContain("Pace médio", detalhe);
        Assert.Contains("30,0 km/h", detalhe);
        Assert.Contains("210 W", detalhe);
        Assert.Contains("225 W", detalhe);
        Assert.Contains("88 rpm", detalhe);
        Assert.Contains("850 m", detalhe);

        Assert.Contains("30,0 km/h · 210 W · PN 225 W · 88 rpm · elev. 850 m", await HtmlAsync(atleta, "/registrar"));
    }

    [Fact]
    public async Task Atleta_RegistraEmMilha_ElevacaoEmPesViraMetros()
    {
        var c = await CenarioAsync(UnidadeDistancia.Milha);
        var atleta = await app.LoginAsync(c.Atleta.Email!);
        Assert.Contains("Ganho de elevação (ft)", await HtmlAsync(atleta, FeedbackRoutes.RegistrarTreino(c.TreinoId)));

        var resp = await atleta.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.TreinoId), Form("40", "2789"));
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        var e = await ExecucaoAsync(c.TreinoId);
        Assert.Equal(64374, e.DistanciaRealM);
        Assert.Equal(850, e.MetricasEspecificas["elevacaoGanhoM"]);

        // O atleta vê em mph/ft (inclusive ao editar); o treinador, na unidade dele (km).
        var detalhe = await HtmlAsync(atleta, FeedbackRoutes.Detalhe(c.TreinoId));
        Assert.Contains("mph", detalhe);
        Assert.Contains("2.789 ft", detalhe);
        Assert.Contains("value=\"2789\"", await HtmlAsync(atleta, FeedbackRoutes.RegistrarTreino(c.TreinoId)));
        var doTreinador = await HtmlAsync(await app.LoginAsync(c.Coach.Email!), FeedbackRoutes.Detalhe(c.TreinoId));
        Assert.Contains("km/h", doTreinador);
        Assert.Contains("850 m", doTreinador);
    }

    [Fact]
    public async Task SemDistanciaNemMetricas_Registra_SemVelocidade()
    {
        var c = await CenarioAsync();
        var atleta = await app.LoginAsync(c.Atleta.Email!);
        var form = Form("", "");
        foreach (var chave in form.Keys.Where(k => k.StartsWith("Input.Metricas")).ToList()) form[chave] = "";
        Assert.Equal(HttpStatusCode.Redirect, (await atleta.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.TreinoId), form)).StatusCode);

        var e = await ExecucaoAsync(c.TreinoId);
        Assert.Null(e.DistanciaRealM);
        Assert.Null(e.PaceMedioSegKm);
        Assert.Empty(e.MetricasEspecificas);
        Assert.Equal(480, e.CargaSrpe);
        Assert.DoesNotContain("Velocidade média", await HtmlAsync(atleta, FeedbackRoutes.Detalhe(c.TreinoId)));
    }

    [Theory]
    [InlineData("40000", "Ganho de elevação: entre 0 ft e 32.808 ft.")]
    [InlineData("abc", "Elevação inválida. Ex.: 2789 (em ft).")]
    public async Task ElevacaoInvalida_MostraErroNaUnidadeDoAtleta_ENaoGrava(string elevacao, string erro)
    {
        var c = await CenarioAsync(UnidadeDistancia.Milha);
        var atleta = await app.LoginAsync(c.Atleta.Email!);
        var resp = await atleta.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.TreinoId), Form("40", elevacao));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        Assert.Contains(erro, html);
        Assert.Contains($"value=\"{elevacao}\"", html);
        await app.WithDbAsync(async db => Assert.False(await db.WorkoutExecutions.AnyAsync(x => x.ScheduledWorkoutId == c.TreinoId)));
    }

    [Fact]
    public async Task OutroAtletaOuTreinadorSemVinculo_Recebe404()
    {
        var c = await CenarioAsync();
        var outro = await CenarioAsync();
        var dono = await app.LoginAsync(c.Atleta.Email!);
        await dono.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.TreinoId), Form("60", "850"));

        var outroAtleta = await app.LoginAsync(outro.Atleta.Email!);
        var outroCoach = await app.LoginAsync(outro.Coach.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await outroAtleta.GetAsync(FeedbackRoutes.RegistrarTreino(c.TreinoId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outroAtleta.GetAsync(FeedbackRoutes.Detalhe(c.TreinoId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outroCoach.GetAsync(FeedbackRoutes.Detalhe(c.TreinoId))).StatusCode);

        // POST direto, com token válido de outra página, também é barrado e não altera o registro do dono.
        var form = Form("99", "1");
        form["__RequestVerificationToken"] = await outroAtleta.AntiforgeryTokenAsync(FeedbackRoutes.RegistrarTreino(outro.TreinoId));
        var post = await outroAtleta.PostAsync(FeedbackRoutes.RegistrarTreino(c.TreinoId), new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        Assert.Equal(60000, (await ExecucaoAsync(c.TreinoId)).DistanciaRealM);

        // /registrar exige papel de atleta: o treinador não chega ao formulário.
        var registroCoach = await outroCoach.GetAsync(FeedbackRoutes.RegistrarTreino(c.TreinoId));
        Assert.NotEqual(HttpStatusCode.OK, registroCoach.StatusCode);
    }
}
