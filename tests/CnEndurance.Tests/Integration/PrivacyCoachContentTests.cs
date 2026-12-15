using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Features.Plans;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Privacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>LGPD: a exclusão do treinador apaga catálogo, planos (com aplicações), grupos e lotes; o atleta fica com os treinos.</summary>
[Collection(AppCollection.Name)]
public class PrivacyCoachContentTests(AppFixture app)
{
    [Fact]
    public async Task ExcluirTreinador_ApagaCatalogoPlanosGruposELotes_EAtletaMantemOsTreinos()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var estrutura = new EstruturaTreino
        {
            Passos = [new() { Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 1800 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z2" } }],
        };

        var (modeloId, planoId, grupoId, loteId) = await app.WithScopeAsync(async sp =>
        {
            var modelo = (await sp.GetRequiredService<ICatalogService>()
                .CriarAsync(coach.Id, new TemplateInput("Rodagem Z2", TipoTreino.Rodagem, null, estrutura, []))).Valor!;
            var planos = sp.GetRequiredService<IPlansService>();
            var plano = (await planos.CriarAsync(coach.Id, new PlanoForm { Nome = "Base 4s", NumeroSemanas = 4 })).Valor!;
            Assert.True((await planos.AdicionarDoModeloAsync(coach.Id, plano.Id, 1, DayOfWeek.Wednesday, modelo.Id)).Ok);
            var inicio = PlanDates.InicioDaSemana(Datas.Hoje()).AddDays(7);
            Assert.True((await planos.AplicarAsync(coach.Id, plano.Id, [atleta.Id], [], inicio)).Ok);
            var grupo = await sp.GetRequiredService<GrupoService>().CriarAsync(coach.Id, "Turma", null, null);
            await sp.GetRequiredService<GrupoService>().AdicionarAsync(coach.Id, grupo.Id, atleta.Id);
            var lote = (await sp.GetRequiredService<IPrescriptionService>()
                .EnviarAsync(coach.Id, new PedidoEnvio(modelo.Id, [atleta.Id], [], [inicio.AddDays(4)]))).Valor!;
            return (modelo.Id, plano.Id, grupo.Id, lote.Id);
        });

        var r = await app.WithScopeAsync(sp => sp.GetRequiredService<IPrivacyService>().DeleteAccountAsync(coach.Id));
        Assert.True(r.Anonimizado); // treinos prescritos continuam no histórico do atleta

        await app.WithDbAsync(async db =>
        {
            Assert.False(await db.WorkoutTemplates.AnyAsync(t => t.Id == modeloId));
            Assert.False(await db.TrainingPlans.AnyAsync(p => p.Id == planoId));
            Assert.False(await db.TrainingPlanItems.AnyAsync(i => i.PlanId == planoId));
            Assert.False(await db.PlanAssignments.AnyAsync(a => a.PlanId == planoId));
            Assert.False(await db.AthleteGroups.AnyAsync(g => g.Id == grupoId));
            Assert.False(await db.AthleteGroupMembers.AnyAsync(m => m.GroupId == grupoId));
            Assert.False(await db.AssignmentBatches.AnyAsync(b => b.Id == loteId));

            var treinos = await db.ScheduledWorkouts.AsNoTracking().Where(w => w.AthleteId == atleta.Id).ToListAsync();
            Assert.Equal(2, treinos.Count); // 1 do plano + 1 do envio, desligados do plano/lote apagados
            Assert.All(treinos, w => { Assert.Null(w.PlanAssignmentId); Assert.Null(w.AssignmentBatchId); Assert.Null(w.TemplateId); });
        });
    }
}
