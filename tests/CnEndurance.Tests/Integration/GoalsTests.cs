using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Tests.Integration;

/// <summary>Provas e objetivos: atleta e treinador vinculado cadastram (CriadoPorId); sem vínculo → 404.</summary>
[Collection(AppCollection.Name)]
public class GoalsTests(AppFixture app)
{
    private static Dictionary<string, string> Campos(string nome, string data = "2027-09-20") => new()
    {
        ["Input.Tipo"] = "Prova",
        ["Input.Modalidade"] = "Corrida",
        ["Input.Nome"] = nome,
        ["Input.Data"] = data,
        ["Input.Distancia"] = "21,1",
        ["Input.TempoAlvo"] = "1:55:00",
        ["Input.Prioridade"] = "A",
    };

    [Fact]
    public async Task TreinadorVinculado_CriaProva_AtletaVe_E_EditaResultado()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var nome = "Meia " + Guid.NewGuid().ToString("N")[..6];

        var clientCoach = await app.LoginAsync(coach.Email!);
        var r = await clientCoach.PostFormAsync($"/provas/editar?atleta={atleta.Id}", Campos(nome));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal($"/provas?atleta={atleta.Id}", r.Headers.Location!.OriginalString);

        AthleteGoal g = null!;
        await app.WithDbAsync(async db => g = await db.AthleteGoals.AsNoTracking().SingleAsync(x => x.AthleteId == atleta.Id && x.Nome == nome));
        Assert.Equal(coach.Id, g.CriadoPorId);
        Assert.Equal(new DateOnly(2027, 9, 20), g.Data);
        Assert.Equal(21100, g.DistanciaM);
        Assert.Equal(GoalPrioridade.A, g.Prioridade);

        var clientAtleta = await app.LoginAsync(atleta.Email!);
        var lista = await (await clientAtleta.GetAsync("/provas")).Content.ReadAsStringAsync();
        Assert.Contains(nome, lista);

        // O atleta edita e registra o resultado.
        var campos = Campos(nome);
        campos["Input.ResultadoTempo"] = "1:52:40";
        var edit = await clientAtleta.PostFormAsync($"/provas/editar/{g.Id}", campos);
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        await app.WithDbAsync(async db => Assert.Equal(6760, (await db.AthleteGoals.AsNoTracking().SingleAsync(x => x.Id == g.Id)).Resultado!.TempoSeg));

        // Erro de validação volta para a página.
        var invalida = await clientAtleta.PostFormAsync("/provas/editar", new() { ["Input.Tipo"] = "Prova", ["Input.Nome"] = "Sem data" });
        Assert.Equal(HttpStatusCode.OK, invalida.StatusCode);
        Assert.Contains("Informe a data da prova", await invalida.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SemVinculo_Ou_OutroAtleta_Recebe404()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var outroAtleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var estranho = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coach.Id, atleta.Id);
        var goalId = Guid.Empty;
        await app.WithDbAsync(async db =>
        {
            var g = new AthleteGoal { AthleteId = atleta.Id, CriadoPorId = atleta.Id, Nome = "Maratona", Data = new DateOnly(2027, 10, 10) };
            db.AthleteGoals.Add(g);
            await db.SaveChangesAsync();
            goalId = g.Id;
        });

        foreach (var u in new[] { estranho, outroAtleta })
        {
            var client = await app.LoginAsync(u.Email!);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/provas?atleta={atleta.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/provas/editar/{goalId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/provas/editar?atleta={atleta.Id}")).StatusCode);
            var post = await client.PostComTokenAsync("/provas", $"/provas/editar?atleta={atleta.Id}", Campos("Invasora"));
            Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
            var excluir = await client.PostComTokenAsync("/provas", $"/provas/editar/{goalId}?handler=Excluir");
            Assert.Equal(HttpStatusCode.NotFound, excluir.StatusCode);
        }
        await app.WithDbAsync(async db =>
        {
            Assert.True(await db.AthleteGoals.AnyAsync(g => g.Id == goalId));
            Assert.False(await db.AthleteGoals.AnyAsync(g => g.AthleteId == atleta.Id && g.Nome == "Invasora"));
        });

        // Vínculo encerrado perde o acesso.
        await app.WithDbAsync(async db =>
        {
            var rel = await db.CoachingRelationships.SingleAsync(r => r.CoachId == coach.Id && r.AthleteId == atleta.Id);
            rel.Status = CoachingStatus.Ended;
            await db.SaveChangesAsync();
        });
        var exCoach = await app.LoginAsync(coach.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await exCoach.GetAsync($"/provas/editar/{goalId}")).StatusCode);
    }
}
