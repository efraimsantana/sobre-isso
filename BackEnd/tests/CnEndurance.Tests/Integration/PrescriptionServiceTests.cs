using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Regras da prescrição: snapshot, customização, envio em massa/desfazer, grupos, conflitos e autorização (§4.7, §5, §9).</summary>
[Collection(AppCollection.Name)]
public class PrescriptionServiceTests(AppFixture app)
{
    private static readonly DateOnly Dia = new(2027, 3, 1);

    private static EstruturaTreino Tiros(int metros = 800, string zona = "Z5") => new()
    {
        Passos =
        [
            new() { Tipo = TipoPasso.Aquecimento, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 900 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z1-Z2" } },
            new()
            {
                Tipo = TipoPasso.Repeticao, Vezes = 6,
                Passos = [new() { Tipo = TipoPasso.Tiro, Duracao = new() { Tipo = TipoDuracao.Distancia, Valor = metros }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = zona } }],
            },
        ],
    };

    private Task<T> Com<T>(Func<IPrescriptionService, Task<T>> f) =>
        app.WithScopeAsync(sp => f(sp.GetRequiredService<IPrescriptionService>()));

    private Task<WorkoutTemplate> CriarModeloAsync(Guid coachId, string nome = "6×800") =>
        app.WithScopeAsync(async sp =>
        {
            var r = await sp.GetRequiredService<ICatalogService>().CriarAsync(coachId, new TemplateInput(nome, TipoTreino.Intervalado, "Pista", Tiros(), ["pista"]));
            Assert.True(r.Ok, string.Join("; ", r.Erros));
            return r.Valor!;
        });

    private async Task<(ApplicationUser Coach, ApplicationUser A1, ApplicationUser A2)> CenarioAsync()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var a1 = await app.CriarUsuarioAsync(Roles.Athlete);
        var a2 = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, a1.Id);
        await app.VincularAsync(coach.Id, a2.Id);
        return (coach, a1, a2);
    }

    [Fact]
    public async Task Snapshot_EditarModelo_NaoAlteraTreinosPrescritos()
    {
        var (coach, a1, _) = await CenarioAsync();
        var modelo = await CriarModeloAsync(coach.Id);

        var r = await Com(s => s.CriarDoModeloAsync(coach.Id, modelo.Id, a1.Id, Dia));
        Assert.True(r.Ok);

        await app.WithScopeAsync(async sp =>
        {
            var u = await sp.GetRequiredService<ICatalogService>().AtualizarAsync(coach.Id, modelo.Id,
                new TemplateInput("10×400", TipoTreino.Intervalado, null, Tiros(400, "Z4"), []));
            Assert.True(u.Ok);
        });

        await app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(x => x.Id == r.Valor!.Id);
            Assert.Equal("6×800", w.Nome);
            Assert.Equal(800, w.Estrutura.Passos[1].Passos![0].Duracao!.Valor);
            Assert.Equal(modelo.Id, w.TemplateId);
            Assert.False(w.Customizado);
        });
    }

    [Fact]
    public async Task Customizar_SoAfetaACopiaDoAtleta()
    {
        var (coach, a1, a2) = await CenarioAsync();
        var modelo = await CriarModeloAsync(coach.Id);
        var envio = await Com(s => s.EnviarAsync(coach.Id, new PedidoEnvio(modelo.Id, [a1.Id, a2.Id], [], [Dia])));
        Assert.True(envio.Ok, string.Join("; ", envio.Erros));

        var (w1, w2) = await app.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var l = await db.ScheduledWorkouts.AsNoTracking().Where(w => w.AssignmentBatchId == envio.Valor!.Id).ToListAsync();
            return (l.Single(w => w.AthleteId == a1.Id), l.Single(w => w.AthleteId == a2.Id));
        });

        // Só a nota: não conta como customização.
        var soNota = await Com(s => s.CustomizarAsync(coach.Id, w1.Id, ConteudoTreino.De(w1), "Capricha!"));
        Assert.True(soNota.Ok);
        Assert.False(soNota.Valor!.Customizado);

        var c = await Com(s => s.CustomizarAsync(coach.Id, w1.Id, ConteudoTreino.De(w1) with { Estrutura = Tiros(600) }, "Capricha!"));
        Assert.True(c.Ok);

        await app.WithDbAsync(async db =>
        {
            var x1 = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.Id == w1.Id);
            var x2 = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.Id == w2.Id);
            var t = await db.WorkoutTemplates.AsNoTracking().SingleAsync(x => x.Id == modelo.Id);
            Assert.True(x1.Customizado);
            Assert.Equal(600, x1.Estrutura.Passos[1].Passos![0].Duracao!.Valor);
            Assert.Equal("Capricha!", x1.NotaDoTreinador);
            Assert.False(x2.Customizado);
            Assert.Equal(800, x2.Estrutura.Passos[1].Passos![0].Duracao!.Valor);
            Assert.Equal(800, t.Estrutura.Passos[1].Passos![0].Duracao!.Valor);
        });
    }

    [Fact]
    public async Task EnvioEmMassa_ParaAtletasEGrupos_EDesfazer_RemoveSoPlanejados()
    {
        var (coach, a1, a2) = await CenarioAsync();
        var a3 = await app.CriarUsuarioAsync(Roles.Athlete);
        var exAluno = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, a3.Id);
        await app.VincularAsync(coach.Id, exAluno.Id, CoachingStatus.Ended);
        var grupo = new AthleteGroup { CoachId = coach.Id, Nome = "Turma 10k" };
        await app.WithDbAsync(async db =>
        {
            db.AthleteGroups.Add(grupo);
            db.AthleteGroupMembers.AddRange(
                new AthleteGroupMember { GroupId = grupo.Id, AthleteId = a2.Id },
                new AthleteGroupMember { GroupId = grupo.Id, AthleteId = a3.Id },
                new AthleteGroupMember { GroupId = grupo.Id, AthleteId = exAluno.Id }); // vínculo encerrado: ignorado
            await db.SaveChangesAsync();
        });
        var modelo = await CriarModeloAsync(coach.Id);
        var pedido = new PedidoEnvio(modelo.Id, [a1.Id, a2.Id], [grupo.Id], [Dia, Dia.AddDays(2)], "Bora!");

        var previa = await Com(s => s.PreVisualizarEnvioAsync(coach.Id, pedido, UnidadeDistancia.Km));
        Assert.True(previa.Ok);
        Assert.Equal(3, previa.Valor!.Atletas.Count);
        Assert.Equal(6, previa.Valor.TotalTreinos);

        var envio = await Com(s => s.EnviarAsync(coach.Id, pedido));
        Assert.True(envio.Ok);
        var lote = envio.Valor!;
        Assert.Equal(AssignmentBatchOrigem.Template, lote.Origem);
        Assert.Equal([grupo.Id], lote.Destinatarios.GrupoIds);

        await app.WithDbAsync(async db =>
        {
            var treinos = await db.ScheduledWorkouts.Where(w => w.AssignmentBatchId == lote.Id).ToListAsync();
            Assert.Equal(6, treinos.Count);
            Assert.DoesNotContain(treinos, w => w.AthleteId == exAluno.Id);
            Assert.All(treinos, w => Assert.Equal("Bora!", w.NotaDoTreinador));
            // Um já foi feito pelo atleta: não pode sumir ao desfazer.
            treinos.First(w => w.AthleteId == a1.Id).Status = WorkoutStatus.Completed;
            await db.SaveChangesAsync();
        });

        var desfazer = await Com(s => s.DesfazerLoteAsync(coach.Id, lote.Id));
        Assert.True(desfazer.Ok);
        Assert.Equal(new DesfazerResultado(5, 1), desfazer.Valor);

        await app.WithDbAsync(async db =>
        {
            var restantes = await db.ScheduledWorkouts.Where(w => w.AssignmentBatchId == lote.Id).ToListAsync();
            Assert.Single(restantes);
            Assert.Equal(WorkoutStatus.Completed, restantes[0].Status);
            Assert.True(await db.AssignmentBatches.AnyAsync(b => b.Id == lote.Id));
        });
    }

    [Fact]
    public async Task Desfazer_TudoPlanejado_RemoveOLote()
    {
        var (coach, a1, _) = await CenarioAsync();
        var modelo = await CriarModeloAsync(coach.Id);
        var envio = await Com(s => s.EnviarAsync(coach.Id, new PedidoEnvio(modelo.Id, [a1.Id], [], [Dia])));
        var d = await Com(s => s.DesfazerLoteAsync(coach.Id, envio.Valor!.Id));
        Assert.Equal(new DesfazerResultado(1, 0), d.Valor);
        await app.WithDbAsync(async db => Assert.False(await db.AssignmentBatches.AnyAsync(b => b.Id == envio.Valor!.Id)));
    }

    [Fact]
    public async Task Ordem_RemarcarDuplicarExcluir()
    {
        var (coach, a1, _) = await CenarioAsync();
        var conteudo = new ConteudoTreino("Rodagem leve", TipoTreino.Rodagem, null, Tiros());
        var t1 = (await Com(s => s.CriarAsync(coach.Id, new RascunhoTreino(a1.Id, Dia, conteudo)))).Valor!;
        var t2 = (await Com(s => s.CriarAsync(coach.Id, new RascunhoTreino(a1.Id, Dia, conteudo)))).Valor!;
        Assert.Equal(0, t1.Ordem);
        Assert.Equal(1, t2.Ordem);

        var rem = await Com(s => s.RemarcarAsync(coach.Id, t2.Id, Dia.AddDays(1)));
        Assert.True(rem.Ok);
        Assert.Equal(Dia.AddDays(1), rem.Valor!.Data);
        Assert.Equal(0, rem.Valor.Ordem);

        var dup = await Com(s => s.DuplicarAsync(coach.Id, t1.Id, Dia.AddDays(7)));
        Assert.True(dup.Ok);
        Assert.NotEqual(t1.Id, dup.Valor!.Id);
        Assert.Equal("Rodagem leve", dup.Valor.Nome);

        Assert.True((await Com(s => s.ExcluirAsync(coach.Id, t1.Id))).Ok);
        await app.WithDbAsync(async db =>
        {
            Assert.False(await db.ScheduledWorkouts.AnyAsync(w => w.Id == t1.Id));
            var feito = await db.ScheduledWorkouts.SingleAsync(w => w.Id == dup.Valor.Id);
            feito.Status = WorkoutStatus.Completed;
            await db.SaveChangesAsync();
        });

        // Treino já registrado: não exclui, não remarca, não customiza.
        Assert.Equal(ResultadoStatus.Invalido, (await Com(s => s.ExcluirAsync(coach.Id, dup.Valor.Id))).Status);
        Assert.Equal(ResultadoStatus.Invalido, (await Com(s => s.RemarcarAsync(coach.Id, dup.Valor.Id, Dia))).Status);
        Assert.Equal(ResultadoStatus.Invalido, (await Com(s => s.CustomizarAsync(coach.Id, dup.Valor.Id, conteudo, null))).Status);
    }

    [Fact]
    public async Task Aviso_QuandoODiaJaTemTreinoDeOutroTreinador()
    {
        var (coachA, atleta, _) = await CenarioAsync();
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coachB.Id, atleta.Id);
        var forca = new ConteudoTreino("Força", TipoTreino.Fortalecimento, null, new EstruturaTreino());
        Assert.True((await Com(s => s.CriarAsync(coachB.Id, new RascunhoTreino(atleta.Id, Dia, forca)))).Ok);

        var r = await Com(s => s.CriarAsync(coachA.Id, new RascunhoTreino(atleta.Id, Dia, new ConteudoTreino("Rodagem", TipoTreino.Rodagem, null, Tiros()))));
        Assert.True(r.Ok);
        var aviso = Assert.Single(r.Avisos);
        Assert.Contains($"Já existe Fortalecimento de {coachB.Nome}", aviso);

        // O próprio treino do treinador não gera aviso.
        var r2 = await Com(s => s.CriarAsync(coachB.Id, new RascunhoTreino(atleta.Id, Dia.AddDays(20), forca)));
        Assert.Empty(r2.Avisos);
    }

    [Fact]
    public async Task Autorizacao_SemVinculo_OutroTreinador_Atleta()
    {
        var (coachA, atleta, _) = await CenarioAsync();
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coachB.Id, atleta.Id);
        var semVinculo = await app.CriarUsuarioAsync(Roles.Coach);
        var pendente = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(pendente.Id, atleta.Id, CoachingStatus.Pending);
        var conteudo = new ConteudoTreino("Rodagem", TipoTreino.Rodagem, null, Tiros());
        var modeloA = await CriarModeloAsync(coachA.Id);

        // Treinador sem vínculo (ou só pendente) não cria treino.
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.CriarAsync(semVinculo.Id, new RascunhoTreino(atleta.Id, Dia, conteudo)))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.CriarAsync(pendente.Id, new RascunhoTreino(atleta.Id, Dia, conteudo)))).Status);
        // Atleta não cria treino para OUTRO atleta (para si mesmo pode — treino próprio, ver MeusTreinos).
        var outroAtleta = await app.CriarUsuarioAsync(Roles.Athlete);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.CriarAsync(atleta.Id, new RascunhoTreino(outroAtleta.Id, Dia, conteudo)))).Status);
        // Nem treino próprio a partir de modelo do treinador.
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.CriarAsync(atleta.Id, new RascunhoTreino(atleta.Id, Dia, conteudo, modeloA.Id)))).Status);
        // Modelo de outro treinador.
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.CriarDoModeloAsync(coachB.Id, modeloA.Id, atleta.Id, Dia))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.EnviarAsync(coachB.Id, new PedidoEnvio(modeloA.Id, [atleta.Id], [], [Dia])))).Status);
        // Envio com um atleta sem vínculo no meio: nada é gravado.
        var estranho = await app.CriarUsuarioAsync(Roles.Athlete);
        var misto = await Com(s => s.EnviarAsync(coachA.Id, new PedidoEnvio(modeloA.Id, [atleta.Id, estranho.Id], [], [Dia.AddDays(40)])));
        Assert.Equal(ResultadoStatus.NaoEncontrado, misto.Status);
        await app.WithDbAsync(async db => Assert.False(await db.ScheduledWorkouts.AnyAsync(w => w.AthleteId == atleta.Id && w.Data == Dia.AddDays(40))));
        // Grupo de outro treinador.
        var grupoB = new AthleteGroup { CoachId = coachB.Id, Nome = "B" };
        await app.WithDbAsync(async db => { db.AthleteGroups.Add(grupoB); await db.SaveChangesAsync(); });
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.EnviarAsync(coachA.Id, new PedidoEnvio(modeloA.Id, [], [grupoB.Id], [Dia])))).Status);

        // Treino do treinador A: B (também ativo) não edita, remarca, duplica, exclui nem desfaz o lote.
        var envio = await Com(s => s.EnviarAsync(coachA.Id, new PedidoEnvio(modeloA.Id, [atleta.Id], [], [Dia])));
        var treinoA = await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.AssignmentBatchId == envio.Valor!.Id));
        Assert.Null(await Com(s => s.ObterParaEdicaoAsync(coachB.Id, treinoA.Id)));
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.CustomizarAsync(coachB.Id, treinoA.Id, conteudo, null))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.RemarcarAsync(coachB.Id, treinoA.Id, Dia.AddDays(1)))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.DuplicarAsync(coachB.Id, treinoA.Id, Dia.AddDays(1)))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.ExcluirAsync(coachB.Id, treinoA.Id))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.DesfazerLoteAsync(coachB.Id, envio.Valor!.Id))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.ExcluirAsync(atleta.Id, treinoA.Id))).Status);

        // Lista: B vê o treino de A, mas marcado como não próprio (resumo); sem vínculo → null.
        var listaB = await Com(s => s.ListarDoAtletaAsync(coachB.Id, atleta.Id, Dia, Dia));
        Assert.Contains(listaB!, t => t.Treino.Id == treinoA.Id && !t.Proprio);
        Assert.Null(await Com(s => s.ListarDoAtletaAsync(semVinculo.Id, atleta.Id, Dia, Dia)));

        // Vínculo encerrado: A perde a edição.
        await app.WithDbAsync(async db =>
        {
            var rel = await db.CoachingRelationships.SingleAsync(r => r.CoachId == coachA.Id && r.AthleteId == atleta.Id);
            rel.Status = CoachingStatus.Ended;
            await db.SaveChangesAsync();
        });
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.ExcluirAsync(coachA.Id, treinoA.Id))).Status);
    }

    [Fact]
    public async Task ModalidadeNaoHabilitada_Rejeitada()
    {
        var (coach, a1, _) = await CenarioAsync();
        var r = await Com(s => s.CriarAsync(coach.Id, new RascunhoTreino(a1.Id, Dia,
            new ConteudoTreino("Pedal", TipoTreino.Fortalecimento, null, new EstruturaTreino(), Modalidade.Ciclismo))));
        Assert.Equal(ResultadoStatus.Invalido, r.Status);
    }
}
