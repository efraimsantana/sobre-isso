using System.Text.Json;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Prescription;

/// <summary>
/// Prescrição de treinos (§4.2 ScheduledWorkout / AssignmentBatch, §4.7 a e d, §5). API pública — a Fase 3
/// (copiar semana, aplicar plano, arrastar no calendário) deve reutilizar estes métodos em vez de gravar
/// ScheduledWorkout direto. Regras aplicadas aqui:
/// <list type="bullet">
/// <item>Somente treinador com vínculo <b>Active</b> cria treinos para o atleta (§5).</item>
/// <item>O atleta cadastra treinos no PRÓPRIO calendário passando o próprio id como <c>coachId</c>
/// (treino próprio: CoachId == AthleteId, sem lote, sem notificação).</item>
/// <item>Somente quem criou edita / remarca / duplica / exclui: o treinador que prescreveu (com vínculo ativo) ou o
/// atleta no treino próprio. O atleta nunca altera treino enviado pelo treinador.</item>
/// <item>Snapshot: o conteúdo é COPIADO; editar o modelo não altera treinos já prescritos.</item>
/// <item>Editar a cópia de um atleta marca <c>Customizado = true</c>.</item>
/// <item>Treino já registrado (Status ≠ Planned) não é alterado nem excluído.</item>
/// <item>Treino de outro treinador no mesmo dia gera aviso (<see cref="Resultado{T}.Avisos"/>), não bloqueia.</item>
/// </list>
/// <see cref="ResultadoStatus.NaoEncontrado"/> significa "não existe ou sem permissão" → responda 404.
/// </summary>
public interface IPrescriptionService
{
    /// <summary>
    /// Núcleo: cria treinos a partir de rascunhos (todos do mesmo treinador). Valida vínculo ativo com TODOS os atletas
    /// (algum sem vínculo → NaoEncontrado, nada é gravado), modalidade/tipo e estrutura. Com <paramref name="lote"/>
    /// cria um AssignmentBatch e liga os treinos a ele (desfazível). Avisos trazem conflitos com outros treinadores.
    /// </summary>
    Task<Resultado<IReadOnlyList<ScheduledWorkout>>> PrescreverAsync(Guid coachId, IReadOnlyList<RascunhoTreino> rascunhos,
        OrigemLote? lote = null, CancellationToken ct = default);

    /// <summary>Treino avulso (ou a partir de um conteúdo qualquer) para um atleta.</summary>
    Task<Resultado<ScheduledWorkout>> CriarAsync(Guid coachId, RascunhoTreino rascunho, CancellationToken ct = default);

    /// <summary>Copia um modelo do catálogo do treinador para um atleta numa data (sem lote).</summary>
    Task<Resultado<ScheduledWorkout>> CriarDoModeloAsync(Guid coachId, Guid templateId, Guid athleteId, DateOnly data,
        string? nota = null, CancellationToken ct = default);

    /// <summary>Pré-visualização por atleta (paces convertidos pelas zonas de cada um, unidade de quem vê) e conflitos.</summary>
    Task<Resultado<PreviaEnvio>> PreVisualizarEnvioAsync(Guid coachId, PedidoEnvio pedido, UnidadeDistancia unidade, CancellationToken ct = default);

    /// <summary>Envio em massa de um modelo para atletas e grupos em uma ou mais datas (cria AssignmentBatch).</summary>
    Task<Resultado<AssignmentBatch>> EnviarAsync(Guid coachId, PedidoEnvio pedido, CancellationToken ct = default);

    /// <summary>Desfaz um envio: remove só os treinos ainda Planned (de atletas com vínculo ativo); os demais ficam.</summary>
    Task<Resultado<DesfazerResultado>> DesfazerLoteAsync(Guid coachId, Guid loteId, CancellationToken ct = default);

    Task<IReadOnlyList<LoteResumo>> LotesRecentesAsync(Guid coachId, int quantidade = 10, CancellationToken ct = default);
    Task<LoteDetalhe?> ObterLoteAsync(Guid coachId, Guid loteId, CancellationToken ct = default);

    /// <summary>Treino que o treinador pode editar (prescreveu e tem vínculo ativo); senão null.</summary>
    Task<ScheduledWorkout?> ObterParaEdicaoAsync(Guid coachId, Guid workoutId, CancellationToken ct = default);

    /// <summary>
    /// Customiza a cópia de um atleta (conteúdo e nota). Marca Customizado quando o conteúdo muda e veio de modelo/lote/plano.
    /// Com <paramref name="novaData"/> também remarca na mesma operação (uma única notificação "Treino alterado").
    /// </summary>
    Task<Resultado<ScheduledWorkout>> CustomizarAsync(Guid coachId, Guid workoutId, ConteudoTreino conteudo, string? nota,
        DateOnly? novaData = null, CancellationToken ct = default);

    /// <summary>Muda a data (ex.: arrastar no calendário).</summary>
    Task<Resultado<ScheduledWorkout>> RemarcarAsync(Guid coachId, Guid workoutId, DateOnly novaData, CancellationToken ct = default);

    /// <summary>Cria uma cópia do treino (mesmo atleta) em outra data.</summary>
    Task<Resultado<ScheduledWorkout>> DuplicarAsync(Guid coachId, Guid workoutId, DateOnly data, CancellationToken ct = default);

    Task<Resultado<bool>> ExcluirAsync(Guid coachId, Guid workoutId, CancellationToken ct = default);

    /// <summary>Treinos de OUTROS treinadores nos dias informados (para avisos).</summary>
    Task<IReadOnlyList<ConflitoDia>> ConflitosAsync(Guid coachId, IReadOnlyCollection<Guid> athleteIds, IReadOnlyCollection<DateOnly> datas, CancellationToken ct = default);

    /// <summary>Atletas (vínculo ativo) a partir de atletas e grupos do treinador. Id de outro treinador/sem vínculo → null.</summary>
    Task<IReadOnlyList<Guid>?> ExpandirDestinatariosAsync(Guid coachId, IReadOnlyCollection<Guid> atletaIds, IReadOnlyCollection<Guid> grupoIds, CancellationToken ct = default);

    /// <summary>Treinos do atleta no período, para quem pode ver os dados dele (atleta ou treinador ativo); null = sem permissão.</summary>
    Task<IReadOnlyList<TreinoListado>?> ListarDoAtletaAsync(Guid viewerId, Guid athleteId, DateOnly de, DateOnly ate, CancellationToken ct = default);
}

public sealed class PrescriptionService(
    AppDbContext db,
    ICoachingAccess access,
    IModalidades modalidades,
    ICatalogService catalog,
    IAthleteZonesService zonas,
    IPrescriptionNotifier notifier) : IPrescriptionService
{
    public const int MaxDatasPorEnvio = 31;
    public const int MaxTreinosPorOperacao = 2000;

    private const string ErroJaRegistrado = "Este treino já foi registrado pelo atleta e não pode mais ser alterado.";

    // ---------- Núcleo ----------

    public async Task<Resultado<IReadOnlyList<ScheduledWorkout>>> PrescreverAsync(Guid coachId, IReadOnlyList<RascunhoTreino> rascunhos,
        OrigemLote? lote = null, CancellationToken ct = default)
    {
        if (rascunhos.Count == 0) return Resultado<IReadOnlyList<ScheduledWorkout>>.Invalido("Nada para enviar.");
        if (rascunhos.Count > MaxTreinosPorOperacao) return Resultado<IReadOnlyList<ScheduledWorkout>>.Invalido("Treinos demais de uma vez.");

        var atletas = rascunhos.Select(r => r.AthleteId).Distinct().ToList();
        var proprio = atletas.Count == 1 && access.CanCreateOwnWorkout(coachId, atletas[0]);
        if (proprio)
        {
            // Treino próprio do atleta: sem lote, modelo ou plano (isso é do treinador).
            if (lote is not null || rascunhos.Any(r => r.TemplateId is not null || r.PlanAssignmentId is not null))
                return Resultado<IReadOnlyList<ScheduledWorkout>>.NaoEncontrado();
        }
        else
        {
            var ativos = await access.ActiveAthleteIds(coachId).Where(id => atletas.Contains(id)).ToListAsync(ct);
            if (ativos.Count != atletas.Count) return Resultado<IReadOnlyList<ScheduledWorkout>>.NaoEncontrado();
        }

        var erros = rascunhos.Select(r => (r.Conteudo, r.NotaDoTreinador)).Distinct()
            .SelectMany(x => ValidarConteudo(x.Conteudo, x.NotaDoTreinador)).Distinct().ToList();
        if (erros.Count > 0) return Resultado<IReadOnlyList<ScheduledWorkout>>.Invalido(erros);

        Guid? loteId = null;
        if (lote is not null)
        {
            var batch = new AssignmentBatch { CoachId = coachId, Origem = lote.Origem, TemplateId = lote.TemplateId, Destinatarios = lote.Destinatarios };
            db.AssignmentBatches.Add(batch);
            loteId = batch.Id;
        }

        var datas = rascunhos.Select(r => r.Data).Distinct().ToList();
        var ordens = await db.ScheduledWorkouts
            .Where(w => atletas.Contains(w.AthleteId) && datas.Contains(w.Data))
            .GroupBy(w => new { w.AthleteId, w.Data })
            .Select(g => new { g.Key.AthleteId, g.Key.Data, Max = g.Max(w => w.Ordem) })
            .ToDictionaryAsync(x => (x.AthleteId, x.Data), x => x.Max, ct);

        var agora = DateTime.UtcNow;
        var criados = new List<ScheduledWorkout>(rascunhos.Count);
        foreach (var r in rascunhos)
        {
            var chave = (r.AthleteId, r.Data);
            var ordem = ordens.TryGetValue(chave, out var max) ? max + 1 : 0;
            ordens[chave] = ordem;
            var w = new ScheduledWorkout
            {
                AthleteId = r.AthleteId,
                CoachId = coachId,
                Data = r.Data,
                Ordem = ordem,
                TemplateId = r.TemplateId,
                PlanAssignmentId = r.PlanAssignmentId,
                AssignmentBatchId = loteId,
                NotaDoTreinador = Limpar(r.NotaDoTreinador),
                Status = WorkoutStatus.Planned,
                CriadoEm = agora,
                AtualizadoEm = agora,
            };
            AplicarConteudo(w, r.Conteudo);
            criados.Add(w);
        }
        db.ScheduledWorkouts.AddRange(criados);
        await db.SaveChangesAsync(ct);

        var conflitos = await ConflitosAsync(coachId, atletas, datas, ct);
        var avisos = Mensagens(conflitos);
        if (!proprio) avisos.AddRange(await AvisosModalidadeAsync(coachId, rascunhos, ct));
        await notifier.TreinosPrescritosAsync(coachId, criados, ct);
        return Resultado<IReadOnlyList<ScheduledWorkout>>.Sucesso(criados, avisos);
    }

    /// <summary>
    /// Modalidade do treino fora do vínculo (ex.: Fortalecimento num vínculo só de Corrida): por enquanto só avisa,
    /// não bloqueia (docs/PLANO-FORTALECIMENTO.md §7).
    /// </summary>
    private async Task<List<string>> AvisosModalidadeAsync(Guid coachId, IReadOnlyList<RascunhoTreino> rascunhos, CancellationToken ct)
    {
        var atletas = rascunhos.Select(r => r.AthleteId).Distinct().ToList();
        var vinculos = await db.CoachingRelationships.AsNoTracking()
            .Where(r => r.CoachId == coachId && r.Status == CoachingStatus.Active && atletas.Contains(r.AthleteId))
            .Select(r => new { r.AthleteId, r.Modalidades, r.Athlete.Nome })
            .ToListAsync(ct);
        return rascunhos
            .Select(r => (r.AthleteId, r.Conteudo.Modalidade))
            .Distinct()
            .SelectMany(x => vinculos.Where(v => v.AthleteId == x.AthleteId && !v.Modalidades.Contains(x.Modalidade))
                .Select(v => $"{TiposTreino.RotuloModalidade(x.Modalidade)} não está no seu vínculo com {v.Nome}. O treino foi enviado; combine com o atleta e ajuste o vínculo."))
            .Distinct()
            .ToList();
    }

    public async Task<Resultado<ScheduledWorkout>> CriarAsync(Guid coachId, RascunhoTreino rascunho, CancellationToken ct = default)
    {
        var r = await PrescreverAsync(coachId, [rascunho], null, ct);
        return r.Ok ? Resultado<ScheduledWorkout>.Sucesso(r.Valor![0], r.Avisos) : new(r.Status, null, r.Erros, r.Avisos);
    }

    public async Task<Resultado<ScheduledWorkout>> CriarDoModeloAsync(Guid coachId, Guid templateId, Guid athleteId, DateOnly data,
        string? nota = null, CancellationToken ct = default)
    {
        var t = await catalog.ObterAsync(coachId, templateId, ct);
        if (t is null) return Resultado<ScheduledWorkout>.NaoEncontrado();
        return await CriarAsync(coachId, new RascunhoTreino(athleteId, data, ConteudoTreino.De(t), t.Id, nota), ct);
    }

    // ---------- Envio em massa ----------

    public async Task<Resultado<PreviaEnvio>> PreVisualizarEnvioAsync(Guid coachId, PedidoEnvio pedido, UnidadeDistancia unidade, CancellationToken ct = default)
    {
        var (status, modelo, atletas, erros) = await PrepararEnvioAsync(coachId, pedido, ct);
        if (status != ResultadoStatus.Ok) return new(status, null, erros, []);

        var datas = pedido.Datas.Distinct().Order().ToList();
        var nomes = await db.Users.Where(u => atletas.Contains(u.Id)).Select(u => new { u.Id, u.Nome }).ToDictionaryAsync(u => u.Id, u => u.Nome, ct);
        var refs = await zonas.ObterVariosAsync(atletas, modelo!.Modalidade, ct);
        var modeloZonas = await zonas.ModeloDoTreinadorAsync(coachId, ct);
        var conflitos = await ConflitosAsync(coachId, atletas, datas, ct);

        var previas = atletas
            .Select(id => new PreviaAtleta(
                id,
                nomes.GetValueOrDefault(id, ""),
                WorkoutStructureRenderer.Montar(modelo.Estrutura, refs.GetValueOrDefault(id), modeloZonas, unidade, modalidade: modelo.Modalidade),
                conflitos.Where(c => c.AthleteId == id).ToList()))
            .OrderBy(p => p.Nome)
            .ToList();
        return Resultado<PreviaEnvio>.Sucesso(new PreviaEnvio(modelo, datas, previas), Mensagens(conflitos));
    }

    public async Task<Resultado<AssignmentBatch>> EnviarAsync(Guid coachId, PedidoEnvio pedido, CancellationToken ct = default)
    {
        var (status, modelo, atletas, erros) = await PrepararEnvioAsync(coachId, pedido, ct);
        if (status != ResultadoStatus.Ok) return new(status, null, erros, []);

        var conteudo = ConteudoTreino.De(modelo!);
        var rascunhos = (from a in atletas
                         from d in pedido.Datas.Distinct().Order()
                         select new RascunhoTreino(a, d, conteudo, modelo!.Id, pedido.NotaDoTreinador)).ToList();
        var destinatarios = new DestinatariosEnvio { AtletaIds = pedido.AtletaIds.Distinct().ToList(), GrupoIds = pedido.GrupoIds.Distinct().ToList() };
        var r = await PrescreverAsync(coachId, rascunhos, new OrigemLote(AssignmentBatchOrigem.Template, destinatarios, modelo!.Id), ct);
        if (!r.Ok) return new(r.Status, null, r.Erros, r.Avisos);

        var loteId = r.Valor![0].AssignmentBatchId!.Value;
        var lote = await db.AssignmentBatches.AsNoTracking().SingleAsync(b => b.Id == loteId, ct);
        return Resultado<AssignmentBatch>.Sucesso(lote, r.Avisos);
    }

    private async Task<(ResultadoStatus, WorkoutTemplate?, List<Guid>, List<string>)> PrepararEnvioAsync(Guid coachId, PedidoEnvio pedido, CancellationToken ct)
    {
        var modelo = await catalog.ObterAsync(coachId, pedido.TemplateId, ct);
        if (modelo is null) return (ResultadoStatus.NaoEncontrado, null, [], []);

        var erros = new List<string>();
        var datas = pedido.Datas.Distinct().ToList();
        if (datas.Count == 0) erros.Add("Escolha pelo menos uma data.");
        if (datas.Count > MaxDatasPorEnvio) erros.Add($"No máximo {MaxDatasPorEnvio} datas por envio.");

        var atletas = await ExpandirDestinatariosAsync(coachId, pedido.AtletaIds, pedido.GrupoIds, ct);
        if (atletas is null) return (ResultadoStatus.NaoEncontrado, null, [], []);
        if (atletas.Count == 0) erros.Add("Escolha pelo menos um atleta ou grupo (com atletas ativos).");
        return (erros.Count > 0 ? ResultadoStatus.Invalido : ResultadoStatus.Ok, modelo, atletas.ToList(), erros);
    }

    public async Task<IReadOnlyList<Guid>?> ExpandirDestinatariosAsync(Guid coachId, IReadOnlyCollection<Guid> atletaIds, IReadOnlyCollection<Guid> grupoIds, CancellationToken ct = default)
    {
        var ativos = access.ActiveAthleteIds(coachId);
        var diretos = atletaIds.Distinct().ToList();
        if (diretos.Count > 0)
        {
            var validos = await ativos.Where(id => diretos.Contains(id)).CountAsync(ct);
            if (validos != diretos.Count) return null;
        }

        var grupos = grupoIds.Distinct().ToList();
        var membros = new List<Guid>();
        if (grupos.Count > 0)
        {
            var meus = await db.AthleteGroups.Where(g => g.CoachId == coachId && grupos.Contains(g.Id)).CountAsync(ct);
            if (meus != grupos.Count) return null;
            // Só membros com vínculo ativo (vínculo encerrado tira o atleta do grupo, mas filtramos por garantia).
            membros = await db.AthleteGroupMembers
                .Where(m => grupos.Contains(m.GroupId) && ativos.Contains(m.AthleteId))
                .Select(m => m.AthleteId).Distinct().ToListAsync(ct);
        }
        return diretos.Concat(membros).Distinct().ToList();
    }

    public async Task<Resultado<DesfazerResultado>> DesfazerLoteAsync(Guid coachId, Guid loteId, CancellationToken ct = default)
    {
        var lote = await db.AssignmentBatches.FirstOrDefaultAsync(b => b.Id == loteId && b.CoachId == coachId, ct);
        if (lote is null) return Resultado<DesfazerResultado>.NaoEncontrado();

        var ativos = access.ActiveAthleteIds(coachId);
        var treinos = await db.ScheduledWorkouts.Where(w => w.AssignmentBatchId == loteId && w.CoachId == coachId).ToListAsync(ct);
        var idsDoLote = treinos.Select(t => t.AthleteId).Distinct().ToList();
        var ativosDoLote = await ativos.Where(id => idsDoLote.Contains(id)).ToListAsync(ct);
        var remover = treinos.Where(t => t.Status == WorkoutStatus.Planned && ativosDoLote.Contains(t.AthleteId)).ToList();

        db.ScheduledWorkouts.RemoveRange(remover);
        var mantidos = treinos.Count - remover.Count;
        if (mantidos == 0) db.AssignmentBatches.Remove(lote);
        await db.SaveChangesAsync(ct);
        if (remover.Count > 0) await notifier.TreinosRemovidosAsync(coachId, remover, ct);
        return Resultado<DesfazerResultado>.Sucesso(new DesfazerResultado(remover.Count, mantidos));
    }

    public async Task<IReadOnlyList<LoteResumo>> LotesRecentesAsync(Guid coachId, int quantidade = 10, CancellationToken ct = default)
    {
        var lotes = await db.AssignmentBatches.AsNoTracking()
            .Where(b => b.CoachId == coachId)
            .OrderByDescending(b => b.CriadoEm).Take(quantidade)
            .Select(b => new
            {
                Lote = b,
                Nome = db.WorkoutTemplates.Where(t => t.Id == b.TemplateId).Select(t => t.Nome).FirstOrDefault(),
                Total = db.ScheduledWorkouts.Count(w => w.AssignmentBatchId == b.Id),
                Planejados = db.ScheduledWorkouts.Count(w => w.AssignmentBatchId == b.Id && w.Status == WorkoutStatus.Planned),
            })
            .ToListAsync(ct);
        return lotes.Select(x => new LoteResumo(x.Lote, x.Nome, x.Total, x.Planejados)).ToList();
    }

    public async Task<LoteDetalhe?> ObterLoteAsync(Guid coachId, Guid loteId, CancellationToken ct = default)
    {
        var lote = await db.AssignmentBatches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == loteId && b.CoachId == coachId, ct);
        if (lote is null) return null;
        var nome = lote.TemplateId is Guid tid ? await db.WorkoutTemplates.Where(t => t.Id == tid).Select(t => t.Nome).FirstOrDefaultAsync(ct) : null;
        var ativos = access.ActiveAthleteIds(coachId);
        var treinos = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.AssignmentBatchId == loteId && w.CoachId == coachId && ativos.Contains(w.AthleteId))
            .OrderBy(w => w.Data).ThenBy(w => w.Athlete.Nome)
            .Select(w => new { Treino = w, w.Athlete.Nome })
            .ToListAsync(ct);
        return new LoteDetalhe(lote, nome, treinos.Select(x => (x.Treino, x.Nome)).ToList());
    }

    // ---------- Treino individual ----------

    public async Task<ScheduledWorkout?> ObterParaEdicaoAsync(Guid coachId, Guid workoutId, CancellationToken ct = default)
    {
        var w = await db.ScheduledWorkouts.FirstOrDefaultAsync(x => x.Id == workoutId, ct);
        return w is not null && await access.CanEditWorkoutAsync(coachId, w, ct) ? w : null;
    }

    public async Task<Resultado<ScheduledWorkout>> CustomizarAsync(Guid coachId, Guid workoutId, ConteudoTreino conteudo, string? nota,
        DateOnly? novaData = null, CancellationToken ct = default)
    {
        var w = await ObterParaEdicaoAsync(coachId, workoutId, ct);
        if (w is null) return Resultado<ScheduledWorkout>.NaoEncontrado();
        if (w.Status != WorkoutStatus.Planned) return Resultado<ScheduledWorkout>.Invalido(ErroJaRegistrado);
        var erros = ValidarConteudo(conteudo, nota);
        if (erros.Count > 0) return Resultado<ScheduledWorkout>.Invalido(erros);

        var mudou = !MesmoConteudo(ConteudoTreino.De(w), conteudo);
        AplicarConteudo(w, conteudo);
        w.NotaDoTreinador = Limpar(nota);
        if (mudou && (w.TemplateId ?? w.AssignmentBatchId ?? w.PlanAssignmentId) is not null) w.Customizado = true;
        if (novaData is DateOnly d && d != w.Data)
        {
            w.Ordem = await ProximaOrdemAsync(w.AthleteId, d, ct);
            w.Data = d;
        }
        w.AtualizadoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await notifier.TreinoAlteradoAsync(coachId, w, ct);
        return Resultado<ScheduledWorkout>.Sucesso(w, Mensagens(await ConflitosAsync(coachId, [w.AthleteId], [w.Data], ct)));
    }

    public async Task<Resultado<ScheduledWorkout>> RemarcarAsync(Guid coachId, Guid workoutId, DateOnly novaData, CancellationToken ct = default)
    {
        var w = await ObterParaEdicaoAsync(coachId, workoutId, ct);
        if (w is null) return Resultado<ScheduledWorkout>.NaoEncontrado();
        if (w.Status != WorkoutStatus.Planned) return Resultado<ScheduledWorkout>.Invalido(ErroJaRegistrado);
        if (w.Data != novaData)
        {
            w.Ordem = await ProximaOrdemAsync(w.AthleteId, novaData, ct);
            w.Data = novaData;
            w.AtualizadoEm = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            await notifier.TreinoAlteradoAsync(coachId, w, ct);
        }
        return Resultado<ScheduledWorkout>.Sucesso(w, Mensagens(await ConflitosAsync(coachId, [w.AthleteId], [w.Data], ct)));
    }

    public async Task<Resultado<ScheduledWorkout>> DuplicarAsync(Guid coachId, Guid workoutId, DateOnly data, CancellationToken ct = default)
    {
        var w = await ObterParaEdicaoAsync(coachId, workoutId, ct);
        if (w is null) return Resultado<ScheduledWorkout>.NaoEncontrado();
        var r = await CriarAsync(coachId, new RascunhoTreino(w.AthleteId, data, ConteudoTreino.De(w), w.TemplateId, w.NotaDoTreinador), ct);
        if (r.Ok && w.Customizado)
        {
            r.Valor!.Customizado = true;
            await db.SaveChangesAsync(ct);
        }
        return r;
    }

    public async Task<Resultado<bool>> ExcluirAsync(Guid coachId, Guid workoutId, CancellationToken ct = default)
    {
        var w = await ObterParaEdicaoAsync(coachId, workoutId, ct);
        if (w is null) return Resultado<bool>.NaoEncontrado();
        if (w.Status != WorkoutStatus.Planned) return Resultado<bool>.Invalido(ErroJaRegistrado);
        db.ScheduledWorkouts.Remove(w);
        await db.SaveChangesAsync(ct);
        await notifier.TreinosRemovidosAsync(coachId, [w], ct);
        return Resultado<bool>.Sucesso(true);
    }

    // ---------- Consultas ----------

    public async Task<IReadOnlyList<ConflitoDia>> ConflitosAsync(Guid coachId, IReadOnlyCollection<Guid> athleteIds, IReadOnlyCollection<DateOnly> datas, CancellationToken ct = default)
    {
        if (athleteIds.Count == 0 || datas.Count == 0) return [];
        var ids = athleteIds.ToList();
        var dias = datas.ToList();
        var lista = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => ids.Contains(w.AthleteId) && dias.Contains(w.Data) && w.CoachId != coachId)
            .OrderBy(w => w.Data).ThenBy(w => w.Ordem)
            .Select(w => new ConflitoDia(w.AthleteId, w.Data, w.Id, w.Tipo, w.Coach.Nome, w.CoachId == w.AthleteId))
            .ToListAsync(ct);
        return lista;
    }

    public async Task<IReadOnlyList<TreinoListado>?> ListarDoAtletaAsync(Guid viewerId, Guid athleteId, DateOnly de, DateOnly ate, CancellationToken ct = default)
    {
        if (!await access.CanViewAthleteDataAsync(viewerId, athleteId, ct)) return null;
        var lista = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.AthleteId == athleteId && w.Data >= de && w.Data <= ate)
            .OrderBy(w => w.Data).ThenBy(w => w.Ordem)
            .Select(w => new
            {
                Treino = w,
                w.Coach.Nome,
                Cor = db.CoachProfiles.Where(p => p.UserId == w.CoachId).Select(p => p.CorNoCalendario).FirstOrDefault(),
                TemExecucao = db.WorkoutExecutions.Any(e => e.ScheduledWorkoutId == w.Id),
            })
            .ToListAsync(ct);
        return lista.Select(x => new TreinoListado(x.Treino, x.Treino.CoachId == viewerId, x.Nome, x.Cor ?? "#FD5602", x.TemExecucao)).ToList();
    }

    // ---------- Auxiliares ----------

    private List<string> ValidarConteudo(ConteudoTreino c, string? nota)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(c.Nome)) erros.Add("Dê um nome ao treino.");
        else if (c.Nome.Trim().Length > 120) erros.Add("Nome muito longo (máximo 120 caracteres).");
        if (c.Descricao?.Length > 4000) erros.Add("Descrição muito longa.");
        if (nota?.Length > 2000) erros.Add("Nota muito longa (máximo 2000 caracteres).");
        if (!modalidades.TipoValido(c.Modalidade, c.Tipo)) erros.Add("Tipo de treino não disponível para esta modalidade.");
        erros.AddRange(EstruturaValidator.Validar(c.Estrutura, c.Modalidade));
        return erros;
    }

    private static void AplicarConteudo(ScheduledWorkout w, ConteudoTreino c)
    {
        w.Nome = c.Nome.Trim();
        w.Tipo = c.Tipo;
        w.Modalidade = c.Modalidade;
        w.Descricao = Limpar(c.Descricao);
        w.Estrutura = CatalogService.Clonar(c.Estrutura); // snapshot independente do modelo
    }

    private static bool MesmoConteudo(ConteudoTreino a, ConteudoTreino b) =>
        a.Nome.Trim() == b.Nome.Trim() && a.Tipo == b.Tipo && a.Modalidade == b.Modalidade
        && (Limpar(a.Descricao) ?? "") == (Limpar(b.Descricao) ?? "")
        && JsonSerializer.Serialize(a.Estrutura, DomainJson.Options) == JsonSerializer.Serialize(b.Estrutura, DomainJson.Options);

    private async Task<int> ProximaOrdemAsync(Guid athleteId, DateOnly data, CancellationToken ct) =>
        (await db.ScheduledWorkouts.Where(w => w.AthleteId == athleteId && w.Data == data).MaxAsync(w => (int?)w.Ordem, ct) ?? -1) + 1;

    private static string? Limpar(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static List<string> Mensagens(IEnumerable<ConflitoDia> conflitos) => conflitos.Select(c => c.Mensagem).Distinct().ToList();
}
