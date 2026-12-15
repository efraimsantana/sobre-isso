using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Features.Plans;
using CnEndurance.Web.Features.Prescription;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Planos de N semanas e copiar semana: via PrescreverAsync (snapshot, lote, notificação), desfazer e acesso indevido.</summary>
[Collection(AppCollection.Name)]
public class PlansTests(AppFixture app)
{
    private static readonly DateOnly Segunda = new(2027, 6, 7);

    private Task<T> ComPlanos<T>(Func<IPlansService, AppDbContext, Task<T>> f) =>
        app.WithScopeAsync(sp => f(sp.GetRequiredService<IPlansService>(), sp.GetRequiredService<AppDbContext>()));

    private Task<T> ComCopia<T>(Func<ICopyWeekService, IPrescriptionService, Task<T>> f) =>
        app.WithScopeAsync(sp => f(sp.GetRequiredService<ICopyWeekService>(), sp.GetRequiredService<IPrescriptionService>()));

    private Task<int> NotificacoesNovoTreinoAsync(Guid userId) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().Notifications.CountAsync(n => n.UserId == userId && n.Tipo == NotificationTypes.NovoTreino));

    private async Task<(ApplicationUser Coach, ApplicationUser A1, ApplicationUser A2)> CenarioAsync()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var a1 = await app.CriarUsuarioAsync(Roles.Athlete);
        var a2 = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, a1.Id);
        await app.VincularAsync(coach.Id, a2.Id);
        return (coach, a1, a2);
    }

    private static ItemAvulsoForm Avulso(string nome) =>
        new() { Nome = nome, Tipo = TipoTreino.Rodagem, Duracao = "40:00", DuracaoTipo = TipoDuracao.Tempo, Zona = "Z2" };

    [Fact]
    public async Task AplicarPlano_ComSemanaParcial_GrupoEAtleta_NotificaUmaVez_E_Desfaz()
    {
        var (coach, a1, a2) = await CenarioAsync();
        var grupoId = Guid.Empty;
        await app.WithDbAsync(async db =>
        {
            var g = new AthleteGroup { CoachId = coach.Id, Nome = "Turma" };
            g.Membros.Add(new AthleteGroupMember { AthleteId = a2.Id });
            db.AthleteGroups.Add(g);
            await db.SaveChangesAsync();
            grupoId = g.Id;
        });

        var plano = await ComPlanos(async (s, _) =>
        {
            var p = (await s.CriarAsync(coach.Id, new PlanoForm { Nome = "Base 2 semanas", NumeroSemanas = 2 })).Valor!;
            Assert.True((await s.AdicionarAvulsoAsync(coach.Id, p.Id, 1, DayOfWeek.Monday, Avulso("S1 seg"), UnidadeDistancia.Km)).Ok);
            Assert.True((await s.AdicionarAvulsoAsync(coach.Id, p.Id, 1, DayOfWeek.Thursday, Avulso("S1 qui"), UnidadeDistancia.Km)).Ok);
            Assert.True((await s.AdicionarAvulsoAsync(coach.Id, p.Id, 2, DayOfWeek.Sunday, Avulso("S2 dom"), UnidadeDistancia.Km)).Ok);
            return p;
        });

        // Começa na quarta: "S1 seg" fica de fora.
        var quarta = Segunda.AddDays(2);
        var r = await ComPlanos((s, _) => s.AplicarAsync(coach.Id, plano.Id, [a1.Id], [grupoId], quarta));
        Assert.True(r.Ok, string.Join(" ", r.Erros));
        Assert.Equal(2, r.Valor!.Atletas);
        Assert.Equal(4, r.Valor.Treinos);
        Assert.Equal(1, r.Valor.Pulados);

        await app.WithDbAsync(async db =>
        {
            var treinos = await db.ScheduledWorkouts.AsNoTracking().Where(w => w.AthleteId == a1.Id).OrderBy(w => w.Data).ToListAsync();
            Assert.Equal(["S1 qui", "S2 dom"], treinos.Select(t => t.Nome).ToArray());
            Assert.Equal([Segunda.AddDays(3), Segunda.AddDays(13)], treinos.Select(t => t.Data).ToArray());
            Assert.All(treinos, t => Assert.NotNull(t.PlanAssignmentId));
            var aplicacao = await db.PlanAssignments.AsNoTracking().SingleAsync(a => a.AthleteId == a1.Id && a.PlanId == plano.Id);
            Assert.Equal(quarta, aplicacao.DataInicio);
        });
        Assert.Equal(1, await NotificacoesNovoTreinoAsync(a1.Id));
        Assert.Equal(1, await NotificacoesNovoTreinoAsync(a2.Id));

        // Snapshot: mudar o plano não muda os treinos prescritos.
        var itemQui = await ComPlanos((_, db) => db.TrainingPlanItems.AsNoTracking().SingleAsync(i => i.PlanId == plano.Id && i.Nome == "S1 qui"));
        await ComPlanos((s, _) => s.RemoverItemAsync(coach.Id, itemQui.Id));
        await app.WithDbAsync(async db => Assert.True(await db.ScheduledWorkouts.AnyAsync(w => w.AthleteId == a1.Id && w.Nome == "S1 qui")));

        // Desfazer a aplicação do a1 com um treino já registrado: só o planejado sai.
        var aplicacoes = await ComPlanos((s, _) => s.AplicacoesAsync(coach.Id, plano.Id));
        Assert.Equal(2, aplicacoes.Count);
        var doA1 = aplicacoes.Single(a => a.Aplicacao.AthleteId == a1.Id);
        var registrado = await ComPlanos((_, db) => db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.AthleteId == a1.Id && w.Nome == "S1 qui"));
        await app.ExecutarDiretoAsync(registrado.Id, 8000, 2400);
        var desfazer = await ComPlanos((s, _) => s.DesfazerAplicacaoAsync(coach.Id, doA1.Aplicacao.Id));
        Assert.True(desfazer.Ok);
        Assert.Equal(1, desfazer.Valor!.Removidos);
        Assert.Equal(1, desfazer.Valor.Mantidos);
        await app.WithDbAsync(async db =>
        {
            Assert.Equal(["S1 qui"], await db.ScheduledWorkouts.Where(w => w.AthleteId == a1.Id).Select(w => w.Nome).ToArrayAsync());
            Assert.Equal(2, await db.ScheduledWorkouts.CountAsync(w => w.AthleteId == a2.Id));
        });

        // Outro treinador não aplica nem desfaz.
        var outro = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(outro.Id, a1.Id);
        Assert.Equal(CnEndurance.Web.Features.Catalog.ResultadoStatus.NaoEncontrado,
            (await ComPlanos((s, _) => s.AplicarAsync(outro.Id, plano.Id, [a1.Id], [], Segunda))).Status);
        var doA2 = aplicacoes.Single(a => a.Aplicacao.AthleteId == a2.Id);
        Assert.False((await ComPlanos((s, _) => s.DesfazerAplicacaoAsync(outro.Id, doA2.Aplicacao.Id))).Ok);
    }

    [Fact]
    public async Task AplicarPlano_AtletaSemVinculo_NadaEGravado()
    {
        var (coach, a1, _) = await CenarioAsync();
        var estranho = await app.CriarUsuarioAsync(Roles.Athlete);
        var plano = await ComPlanos(async (s, _) =>
        {
            var p = (await s.CriarAsync(coach.Id, new PlanoForm { Nome = "P", NumeroSemanas = 1 })).Valor!;
            await s.AdicionarAvulsoAsync(coach.Id, p.Id, 1, DayOfWeek.Friday, Avulso("x"), UnidadeDistancia.Km);
            return p;
        });
        var r = await ComPlanos((s, _) => s.AplicarAsync(coach.Id, plano.Id, [a1.Id, estranho.Id], [], Segunda));
        Assert.Equal(CnEndurance.Web.Features.Catalog.ResultadoStatus.NaoEncontrado, r.Status);
        await app.WithDbAsync(async db =>
        {
            Assert.False(await db.PlanAssignments.AnyAsync(a => a.PlanId == plano.Id));
            Assert.False(await db.ScheduledWorkouts.AnyAsync(w => w.AthleteId == a1.Id));
        });
    }

    [Fact]
    public async Task CopiarSemana_ParaOutroAtletaEGrupo_SoTreinosProprios_ComLoteDesfazivel()
    {
        var (coach, a1, a2) = await CenarioAsync();
        var outroCoach = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(outroCoach.Id, a1.Id);
        await app.CriarTreinoAsync(a1.Id, coach.Id, Segunda.AddDays(1), nome: "Ter tiros", tipo: TipoTreino.Intervalado);
        await app.CriarTreinoAsync(a1.Id, coach.Id, Segunda.AddDays(5), nome: "Sab longao", tipo: TipoTreino.Longao, distanciaPlanejadaM: 18000);
        await app.CriarTreinoAsync(a1.Id, outroCoach.Id, Segunda.AddDays(2), nome: "Do outro", tipo: TipoTreino.Fortalecimento);
        var destino = Segunda.AddDays(14 + 3); // quinta de duas semanas depois

        // Mesmo atleta, outra semana (sem destinatários).
        var r1 = await ComCopia((c, _) => c.CopiarAsync(coach.Id, new PedidoCopiaSemana(a1.Id, Segunda.AddDays(4), destino, [], [])));
        Assert.True(r1.Ok, string.Join(" ", r1.Erros));
        Assert.Equal(AssignmentBatchOrigem.CopiaSemana, r1.Valor!.Origem);
        await app.WithDbAsync(async db =>
        {
            var copias = await db.ScheduledWorkouts.AsNoTracking().Where(w => w.AssignmentBatchId == r1.Valor.Id).OrderBy(w => w.Data).ToListAsync();
            Assert.Equal(["Ter tiros", "Sab longao"], copias.Select(w => w.Nome).ToArray());
            Assert.Equal([Segunda.AddDays(15), Segunda.AddDays(19)], copias.Select(w => w.Data).ToArray());
            Assert.All(copias, w => Assert.Equal(WorkoutStatus.Planned, w.Status));
        });
        Assert.Equal(1, await NotificacoesNovoTreinoAsync(a1.Id));

        // Mesma semana para o mesmo atleta → erro.
        var mesma = await ComCopia((c, _) => c.CopiarAsync(coach.Id, new PedidoCopiaSemana(a1.Id, Segunda, Segunda.AddDays(6), [], [])));
        Assert.False(mesma.Ok);

        // Para outro atleta, mesma semana; e desfazer o lote.
        var r2 = await ComCopia((c, _) => c.CopiarAsync(coach.Id, new PedidoCopiaSemana(a1.Id, Segunda, Segunda, [a2.Id], [])));
        Assert.True(r2.Ok);
        await app.WithDbAsync(async db => Assert.Equal(2, await db.ScheduledWorkouts.CountAsync(w => w.AthleteId == a2.Id && w.AssignmentBatchId == r2.Valor!.Id)));
        var desfazer = await ComCopia((_, p) => p.DesfazerLoteAsync(coach.Id, r2.Valor!.Id));
        Assert.Equal(2, desfazer.Valor!.Removidos);

        // Atleta de outro treinador como destino / origem sem vínculo → NaoEncontrado.
        var estranho = await app.CriarUsuarioAsync(Roles.Athlete);
        Assert.Equal(CnEndurance.Web.Features.Catalog.ResultadoStatus.NaoEncontrado,
            (await ComCopia((c, _) => c.CopiarAsync(coach.Id, new PedidoCopiaSemana(a1.Id, Segunda, Segunda, [estranho.Id], [])))).Status);
        Assert.Equal(CnEndurance.Web.Features.Catalog.ResultadoStatus.NaoEncontrado,
            (await ComCopia((c, _) => c.CopiarAsync(coach.Id, new PedidoCopiaSemana(estranho.Id, Segunda, Segunda.AddDays(7), [], [])))).Status);
    }

    [Fact]
    public async Task Paginas_EditorHtmx_E_AcessoIndevido()
    {
        var (coach, a1, _) = await CenarioAsync();
        var client = await app.LoginAsync(coach.Email!);

        var criar = await client.PostFormAsync("/planos", new() { ["Input.Nome"] = "Plano HTTP", ["Input.NumeroSemanas"] = "3" });
        Assert.Equal(HttpStatusCode.Redirect, criar.StatusCode);
        var url = criar.Headers.Location!.OriginalString;
        var planId = Guid.Parse(url.Split('/').Last());

        var form = await client.GetAsync($"{url}?handler=NovoItem&semana=2&dia=3");
        Assert.Equal(HttpStatusCode.OK, form.StatusCode);
        Assert.Contains("Avulso.Nome", await form.Content.ReadAsStringAsync());

        var add = await client.PostComTokenAsync(url, $"{url}?handler=AdicionarItem&semana=2&dia=3", new()
        {
            ["origem"] = "avulso", ["Avulso.Nome"] = "Rodagem HTTP", ["Avulso.Tipo"] = "Rodagem",
            ["Avulso.DuracaoTipo"] = "Distancia", ["Avulso.Duracao"] = "10", ["Avulso.Zona"] = "Z2",
        });
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        var cel = await add.Content.ReadAsStringAsync();
        Assert.Contains("id=\"cel-2-3\"", cel);
        Assert.Contains("Rodagem HTTP", cel);
        await app.WithDbAsync(async db =>
        {
            var item = await db.TrainingPlanItems.AsNoTracking().SingleAsync(i => i.PlanId == planId);
            Assert.Equal(DayOfWeek.Wednesday, item.DiaSemana);
            Assert.Equal(10000, item.Estrutura.Passos[0].Duracao!.Valor);
        });

        var aplicar = await client.PostFormAsync($"{url}/aplicar", new() { ["Atletas"] = a1.Id.ToString(), ["DataInicio"] = Segunda.ToString("yyyy-MM-dd") });
        Assert.Equal(HttpStatusCode.Redirect, aplicar.StatusCode);
        await app.WithDbAsync(async db => Assert.True(await db.ScheduledWorkouts.AnyAsync(w => w.AthleteId == a1.Id && w.Nome == "Rodagem HTTP" && w.Data == Segunda.AddDays(9))));

        // Outro treinador: plano alheio → 404; atleta (sem papel Coach) → acesso negado.
        var outro = await app.CriarUsuarioAsync(Roles.Coach);
        var clientOutro = await app.LoginAsync(outro.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await clientOutro.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientOutro.GetAsync($"{url}/aplicar")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientOutro.GetAsync($"{url}?handler=NovoItem&semana=1&dia=1")).StatusCode);
        var addOutro = await clientOutro.PostComTokenAsync("/planos", $"{url}?handler=AdicionarItem&semana=1&dia=1", new() { ["origem"] = "avulso", ["Avulso.Nome"] = "x" });
        Assert.Equal(HttpStatusCode.NotFound, addOutro.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientOutro.GetAsync($"/atletas/{a1.Id}/copiar-semana")).StatusCode);

        var clientAtleta = await app.LoginAsync(a1.Email!);
        var negado = await clientAtleta.GetAsync("/planos");
        Assert.True(negado.StatusCode == HttpStatusCode.Forbidden
                    || (negado.StatusCode == HttpStatusCode.Redirect && negado.Headers.Location!.OriginalString.Contains("AccessDenied")));

        // Copiar semana pela página → redireciona para o lote (desfazer).
        await app.CriarTreinoAsync(a1.Id, coach.Id, Segunda.AddDays(30), nome: "Para copiar");
        var semana = PlanDates.InicioDaSemana(Segunda.AddDays(30));
        var copiar = await client.PostFormAsync($"/atletas/{a1.Id}/copiar-semana?semana={semana:yyyy-MM-dd}",
            new() { ["Destino"] = semana.AddDays(7).ToString("yyyy-MM-dd") });
        Assert.Equal(HttpStatusCode.Redirect, copiar.StatusCode);
        Assert.StartsWith("/enviar/lote/", copiar.Headers.Location!.OriginalString);

        // Página do lote identifica a cópia (e a semana de destino), não "Envio".
        var destino = semana.AddDays(7);
        var lote = System.Net.WebUtility.HtmlDecode(await (await client.GetAsync(copiar.Headers.Location!.OriginalString)).Content.ReadAsStringAsync());
        Assert.Contains($"Cópia de semana {destino:dd/MM}–{destino.AddDays(6):dd/MM}", lote);
        Assert.Contains("Desfazer cópia", lote);
    }
}
