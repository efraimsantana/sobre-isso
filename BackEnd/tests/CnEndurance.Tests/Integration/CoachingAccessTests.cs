using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Regras da §5 sobre o serviço central de acesso (exemplo para os testes de autorização das features).</summary>
[Collection(AppCollection.Name)]
public class CoachingAccessTests(AppFixture app)
{
    [Fact]
    public async Task Regras_DeAcesso_AoTreino()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var outroAtleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coachA = await app.CriarUsuarioAsync(Roles.Coach);
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        var semVinculo = await app.CriarUsuarioAsync(Roles.Coach);
        var vinculoA = await app.VincularAsync(coachA.Id, atleta.Id);
        await app.VincularAsync(coachB.Id, atleta.Id);

        var treinoDeA = new ScheduledWorkout { AthleteId = atleta.Id, CoachId = coachA.Id, Data = DateOnly.FromDateTime(DateTime.Today), Nome = "6x800", Tipo = TipoTreino.Intervalado };
        await app.WithDbAsync(async db => { db.ScheduledWorkouts.Add(treinoDeA); await db.SaveChangesAsync(); });

        await app.WithScopeAsync(async sp =>
        {
            var access = sp.GetRequiredService<ICoachingAccess>();
            Assert.True(await access.CanViewAthleteDataAsync(atleta.Id, atleta.Id));
            Assert.True(await access.CanViewAthleteDataAsync(coachB.Id, atleta.Id));
            Assert.False(await access.CanViewAthleteDataAsync(semVinculo.Id, atleta.Id));
            Assert.False(await access.CanViewAthleteDataAsync(outroAtleta.Id, atleta.Id));

            Assert.True(await access.CanViewWorkoutDetailsAsync(coachA.Id, treinoDeA));
            Assert.True(await access.CanViewWorkoutSummaryAsync(coachB.Id, treinoDeA));
            Assert.False(await access.CanViewWorkoutDetailsAsync(coachB.Id, treinoDeA)); // outro treinador: só resumo
            Assert.False(await access.CanEditWorkoutAsync(coachB.Id, treinoDeA));
            Assert.True(await access.CanEditWorkoutAsync(coachA.Id, treinoDeA));
            Assert.True(access.CanRegisterExecution(atleta.Id, treinoDeA));
            Assert.False(access.CanRegisterExecution(coachA.Id, treinoDeA));
            Assert.False(await access.CanReviewAsync(coachA.Id, treinoDeA)); // sem execução ainda
            Assert.False(await access.CanCreateWorkoutForAsync(atleta.Id, atleta.Id)); // atleta não cria treino
        });

        // Encerrou o vínculo → treinador perde todo o acesso, inclusive ao que prescreveu.
        await app.WithDbAsync(async db =>
        {
            var rel = await db.CoachingRelationships.SingleAsync(r => r.Id == vinculoA.Id);
            rel.Status = CoachingStatus.Ended;
            rel.EncerradoEm = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });
        await app.WithScopeAsync(async sp =>
        {
            var access = sp.GetRequiredService<ICoachingAccess>();
            Assert.False(await access.CanViewWorkoutDetailsAsync(coachA.Id, treinoDeA));
            Assert.False(await access.CanEditWorkoutAsync(coachA.Id, treinoDeA));
            Assert.True(await access.CanViewWorkoutDetailsAsync(atleta.Id, treinoDeA)); // atleta mantém o histórico
        });
    }

    [Fact]
    public async Task IndiceUnicoParcial_UmVinculoAbertoPorPar()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coach.Id, atleta.Id, CoachingStatus.Pending);

        await Assert.ThrowsAsync<DbUpdateException>(() => app.VincularAsync(coach.Id, atleta.Id, CoachingStatus.Active));

        // Vínculos encerrados não contam: pode haver histórico + um novo aberto.
        await app.WithDbAsync(async db =>
        {
            var rel = await db.CoachingRelationships.SingleAsync(r => r.AthleteId == atleta.Id && r.CoachId == coach.Id);
            rel.Status = CoachingStatus.Cancelled;
            await db.SaveChangesAsync();
        });
        await app.VincularAsync(coach.Id, atleta.Id, CoachingStatus.Pending);
    }

    [Fact]
    public async Task TreinadorNaoPodeSeVincularASiMesmo()
    {
        var ambos = await app.CriarUsuarioAsync(Roles.Athlete, Roles.Coach);
        await Assert.ThrowsAsync<DbUpdateException>(() => app.VincularAsync(ambos.Id, ambos.Id));
    }

    [Fact]
    public async Task Jsonb_EstruturaDoTreino_IdaEVolta()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var template = new WorkoutTemplate
        {
            CoachId = coach.Id, Nome = "Tiros", Tipo = TipoTreino.Intervalado, Tags = ["pista"],
            Estrutura = new EstruturaTreino
            {
                Passos = [new() { Tipo = TipoPasso.Repeticao, Vezes = 6, Passos = [new() { Tipo = TipoPasso.Tiro, Duracao = new() { Tipo = TipoDuracao.Distancia, Valor = 800 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z5" } }] }],
            },
        };
        await app.WithDbAsync(async db => { db.WorkoutTemplates.Add(template); await db.SaveChangesAsync(); });

        await app.WithDbAsync(async db =>
        {
            var lido = await db.WorkoutTemplates.AsNoTracking().SingleAsync(t => t.Id == template.Id);
            Assert.Equal(6, lido.Estrutura.Passos[0].Vezes);
            Assert.Equal("Z5", lido.Estrutura.Passos[0].Passos![0].Alvo!.Valor);
            Assert.Equal(["pista"], lido.Tags);
            Assert.Equal(Modalidade.Corrida, lido.Modalidade);
        });
    }
}
