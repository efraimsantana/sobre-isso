using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Plans;

public class PlanoForm
{
    public string? Nome { get; set; }
    public string? Descricao { get; set; }
    public string? Objetivo { get; set; }
    public int NumeroSemanas { get; set; } = 4;
    /// <summary>"base, 21k".</summary>
    public string? Tags { get; set; }

    public static PlanoForm De(TrainingPlan p) => new()
    {
        Nome = p.Nome, Descricao = p.Descricao, Objetivo = p.Objetivo, NumeroSemanas = p.NumeroSemanas, Tags = string.Join(", ", p.Tags),
    };
}

/// <summary>Item avulso do plano (sem catálogo): um bloco principal com duração/distância e zona.</summary>
public class ItemAvulsoForm
{
    public string? Nome { get; set; }
    public TipoTreino Tipo { get; set; } = TipoTreino.Rodagem;
    /// <summary>Modalidade escolhida no formulário; só decide para tipo compartilhado (Descanso).</summary>
    public Modalidade? Modalidade { get; set; }
    /// <summary>"45:00" (tempo) ou "8" / "800 m" (distância na unidade de quem edita). Vazio = livre.</summary>
    public string? Duracao { get; set; }
    public TipoDuracao DuracaoTipo { get; set; } = TipoDuracao.Tempo;
    /// <summary>"Z2", "Z1-Z2" (no ciclismo, zona de potência até Z7). Vazio = livre.</summary>
    public string? Zona { get; set; }
    public string? Observacoes { get; set; }
}

public sealed record PlanoResumo(TrainingPlan Plano, int Itens, int Aplicacoes);

public sealed record AplicacaoResumo(PlanAssignment Aplicacao, string NomeAtleta, int Treinos, int Planejados);

public sealed record AplicacaoResultado(int Atletas, int Treinos, int Pulados);

/// <summary>
/// Planos de N semanas (§4.2 TrainingPlan/TrainingPlanItem/PlanAssignment). Somente o treinador dono (§5).
/// Itens são snapshot (editar o modelo do catálogo não muda o plano). Aplicar usa <see cref="IPrescriptionService.PrescreverAsync"/>
/// (vínculo ativo, modalidade, notificação NovoTreino) — nada de ScheduledWorkout gravado direto.
/// </summary>
public interface IPlansService
{
    const int MaxSemanas = 104;
    const int MaxItensPorDia = 5;

    Task<IReadOnlyList<PlanoResumo>> ListarAsync(Guid coachId, bool arquivados = false, CancellationToken ct = default);
    /// <summary>Plano com itens; null se não existe ou é de outro treinador (→ 404).</summary>
    Task<TrainingPlan?> ObterAsync(Guid coachId, Guid planId, CancellationToken ct = default);
    Task<Resultado<TrainingPlan>> CriarAsync(Guid coachId, PlanoForm form, CancellationToken ct = default);
    /// <summary>Diminuir o número de semanas remove os itens das semanas que saíram.</summary>
    Task<Resultado<TrainingPlan>> AtualizarAsync(Guid coachId, Guid planId, PlanoForm form, CancellationToken ct = default);
    Task<Resultado<TrainingPlan>> ArquivarAsync(Guid coachId, Guid planId, bool arquivar, CancellationToken ct = default);
    Task<Resultado<TrainingPlan>> DuplicarAsync(Guid coachId, Guid planId, CancellationToken ct = default);

    Task<Resultado<TrainingPlanItem>> AdicionarDoModeloAsync(Guid coachId, Guid planId, int semana, DayOfWeek dia, Guid templateId, CancellationToken ct = default);
    Task<Resultado<TrainingPlanItem>> AdicionarAvulsoAsync(Guid coachId, Guid planId, int semana, DayOfWeek dia, ItemAvulsoForm form, UnidadeDistancia unidade, CancellationToken ct = default);
    Task<Resultado<TrainingPlanItem>> RemoverItemAsync(Guid coachId, Guid itemId, CancellationToken ct = default);
    /// <summary>Copia todos os itens de uma semana do plano para outra (acrescenta, não substitui).</summary>
    Task<Resultado<int>> CopiarSemanaDoPlanoAsync(Guid coachId, Guid planId, int semanaOrigem, int semanaDestino, CancellationToken ct = default);

    /// <summary>Aplica a atletas e grupos a partir de uma data: um PlanAssignment por atleta + PrescreverAsync.</summary>
    Task<Resultado<AplicacaoResultado>> AplicarAsync(Guid coachId, Guid planId, IReadOnlyCollection<Guid> atletaIds,
        IReadOnlyCollection<Guid> grupoIds, DateOnly dataInicio, CancellationToken ct = default);
    Task<IReadOnlyList<AplicacaoResumo>> AplicacoesAsync(Guid coachId, Guid planId, CancellationToken ct = default);
    /// <summary>Remove os treinos ainda Planned da aplicação (atleta com vínculo ativo); sem restantes, apaga a aplicação.</summary>
    Task<Resultado<DesfazerResultado>> DesfazerAplicacaoAsync(Guid coachId, Guid assignmentId, CancellationToken ct = default);
}

public sealed class PlansService(
    AppDbContext db,
    ICoachingAccess access,
    IModalidades modalidades,
    ICatalogService catalog,
    IPrescriptionService prescricao,
    IPrescriptionNotifier notifier) : IPlansService
{
    public async Task<IReadOnlyList<PlanoResumo>> ListarAsync(Guid coachId, bool arquivados = false, CancellationToken ct = default)
    {
        var lista = await db.TrainingPlans.AsNoTracking()
            .Where(p => p.CoachId == coachId && p.Arquivado == arquivados)
            .OrderBy(p => p.Nome)
            .Select(p => new { Plano = p, Itens = p.Itens.Count, Aplicacoes = db.PlanAssignments.Count(a => a.PlanId == p.Id) })
            .ToListAsync(ct);
        return lista.Select(x => new PlanoResumo(x.Plano, x.Itens, x.Aplicacoes)).ToList();
    }

    public Task<TrainingPlan?> ObterAsync(Guid coachId, Guid planId, CancellationToken ct = default) =>
        db.TrainingPlans.Include(p => p.Itens).FirstOrDefaultAsync(p => p.Id == planId && p.CoachId == coachId, ct);

    public async Task<Resultado<TrainingPlan>> CriarAsync(Guid coachId, PlanoForm form, CancellationToken ct = default)
    {
        var p = new TrainingPlan { CoachId = coachId };
        var erros = Aplicar(p, form);
        if (erros.Count > 0) return Resultado<TrainingPlan>.Invalido(erros);
        db.TrainingPlans.Add(p);
        await db.SaveChangesAsync(ct);
        return Resultado<TrainingPlan>.Sucesso(p);
    }

    public async Task<Resultado<TrainingPlan>> AtualizarAsync(Guid coachId, Guid planId, PlanoForm form, CancellationToken ct = default)
    {
        var p = await ObterAsync(coachId, planId, ct);
        if (p is null) return Resultado<TrainingPlan>.NaoEncontrado();
        var erros = Aplicar(p, form);
        if (erros.Count > 0) return Resultado<TrainingPlan>.Invalido(erros);
        db.TrainingPlanItems.RemoveRange(p.Itens.Where(i => i.Semana > p.NumeroSemanas));
        await db.SaveChangesAsync(ct);
        return Resultado<TrainingPlan>.Sucesso(p);
    }

    public async Task<Resultado<TrainingPlan>> ArquivarAsync(Guid coachId, Guid planId, bool arquivar, CancellationToken ct = default)
    {
        var p = await db.TrainingPlans.FirstOrDefaultAsync(x => x.Id == planId && x.CoachId == coachId, ct);
        if (p is null) return Resultado<TrainingPlan>.NaoEncontrado();
        p.Arquivado = arquivar;
        await db.SaveChangesAsync(ct);
        return Resultado<TrainingPlan>.Sucesso(p);
    }

    public async Task<Resultado<TrainingPlan>> DuplicarAsync(Guid coachId, Guid planId, CancellationToken ct = default)
    {
        var p = await db.TrainingPlans.AsNoTracking().Include(x => x.Itens).FirstOrDefaultAsync(x => x.Id == planId && x.CoachId == coachId, ct);
        if (p is null) return Resultado<TrainingPlan>.NaoEncontrado();
        var copia = new TrainingPlan
        {
            CoachId = coachId,
            Nome = Cortar(p.Nome + " (cópia)", 120),
            Descricao = p.Descricao,
            Objetivo = p.Objetivo,
            NumeroSemanas = p.NumeroSemanas,
            Tags = [.. p.Tags],
            Itens = p.Itens.Select(i => new TrainingPlanItem
            {
                Semana = i.Semana, DiaSemana = i.DiaSemana, Ordem = i.Ordem, TemplateId = i.TemplateId, Modalidade = i.Modalidade,
                Nome = i.Nome, Tipo = i.Tipo, Descricao = i.Descricao, Estrutura = CatalogService.Clonar(i.Estrutura),
            }).ToList(),
        };
        db.TrainingPlans.Add(copia);
        await db.SaveChangesAsync(ct);
        return Resultado<TrainingPlan>.Sucesso(copia);
    }

    // ---------- Itens ----------

    public async Task<Resultado<TrainingPlanItem>> AdicionarDoModeloAsync(Guid coachId, Guid planId, int semana, DayOfWeek dia, Guid templateId, CancellationToken ct = default)
    {
        var p = await ObterAsync(coachId, planId, ct);
        if (p is null) return Resultado<TrainingPlanItem>.NaoEncontrado();
        var t = await catalog.ObterAsync(coachId, templateId, ct);
        if (t is null) return Resultado<TrainingPlanItem>.NaoEncontrado();
        return await AdicionarAsync(p, semana, dia, ConteudoTreino.De(t), t.Id, ct);
    }

    public async Task<Resultado<TrainingPlanItem>> AdicionarAvulsoAsync(Guid coachId, Guid planId, int semana, DayOfWeek dia, ItemAvulsoForm form,
        UnidadeDistancia unidade, CancellationToken ct = default)
    {
        var p = await ObterAsync(coachId, planId, ct);
        if (p is null) return Resultado<TrainingPlanItem>.NaoEncontrado();
        var erros = new List<string>();
        var conteudo = ConteudoAvulso(form, unidade, erros);
        if (erros.Count > 0) return Resultado<TrainingPlanItem>.Invalido(erros);
        return await AdicionarAsync(p, semana, dia, conteudo, null, ct);
    }

    private async Task<Resultado<TrainingPlanItem>> AdicionarAsync(TrainingPlan p, int semana, DayOfWeek dia, ConteudoTreino c, Guid? templateId, CancellationToken ct)
    {
        var erros = new List<string>();
        if (semana < 1 || semana > p.NumeroSemanas) erros.Add("Semana fora do plano.");
        if (!Enum.IsDefined(dia)) erros.Add("Dia inválido.");
        if (p.Itens.Count(i => i.Semana == semana && i.DiaSemana == dia) >= IPlansService.MaxItensPorDia)
            erros.Add($"No máximo {IPlansService.MaxItensPorDia} treinos por dia.");
        erros.AddRange(ValidarConteudo(c));
        if (erros.Count > 0) return Resultado<TrainingPlanItem>.Invalido(erros);

        var item = new TrainingPlanItem
        {
            PlanId = p.Id,
            Semana = semana,
            DiaSemana = dia,
            Ordem = p.Itens.Where(i => i.Semana == semana && i.DiaSemana == dia).Select(i => i.Ordem + 1).DefaultIfEmpty(0).Max(),
            TemplateId = templateId,
            Modalidade = c.Modalidade,
            Nome = c.Nome.Trim(),
            Tipo = c.Tipo,
            Descricao = string.IsNullOrWhiteSpace(c.Descricao) ? null : c.Descricao.Trim(),
            Estrutura = CatalogService.Clonar(c.Estrutura), // snapshot
        };
        db.TrainingPlanItems.Add(item);
        await db.SaveChangesAsync(ct);
        return Resultado<TrainingPlanItem>.Sucesso(item);
    }

    public async Task<Resultado<TrainingPlanItem>> RemoverItemAsync(Guid coachId, Guid itemId, CancellationToken ct = default)
    {
        var item = await db.TrainingPlanItems.FirstOrDefaultAsync(i => i.Id == itemId && i.Plan.CoachId == coachId, ct);
        if (item is null) return Resultado<TrainingPlanItem>.NaoEncontrado();
        db.TrainingPlanItems.Remove(item);
        await db.SaveChangesAsync(ct);
        return Resultado<TrainingPlanItem>.Sucesso(item);
    }

    public async Task<Resultado<int>> CopiarSemanaDoPlanoAsync(Guid coachId, Guid planId, int semanaOrigem, int semanaDestino, CancellationToken ct = default)
    {
        var p = await ObterAsync(coachId, planId, ct);
        if (p is null) return Resultado<int>.NaoEncontrado();
        if (semanaOrigem < 1 || semanaOrigem > p.NumeroSemanas || semanaDestino < 1 || semanaDestino > p.NumeroSemanas)
            return Resultado<int>.Invalido("Semana fora do plano.");
        if (semanaOrigem == semanaDestino) return Resultado<int>.Invalido("Escolha outra semana de destino.");
        var origem = p.Itens.Where(i => i.Semana == semanaOrigem).OrderBy(i => i.DiaSemana).ThenBy(i => i.Ordem).ToList();
        if (origem.Count == 0) return Resultado<int>.Invalido("A semana de origem está vazia.");
        var ordens = p.Itens.Where(i => i.Semana == semanaDestino).GroupBy(i => i.DiaSemana).ToDictionary(g => g.Key, g => g.Max(i => i.Ordem));
        foreach (var i in origem)
        {
            var ordem = ordens.TryGetValue(i.DiaSemana, out var o) ? o + 1 : 0;
            ordens[i.DiaSemana] = ordem;
            db.TrainingPlanItems.Add(new TrainingPlanItem
            {
                PlanId = p.Id, Semana = semanaDestino, DiaSemana = i.DiaSemana, Ordem = ordem, TemplateId = i.TemplateId,
                Modalidade = i.Modalidade, Nome = i.Nome, Tipo = i.Tipo, Descricao = i.Descricao, Estrutura = CatalogService.Clonar(i.Estrutura),
            });
        }
        await db.SaveChangesAsync(ct);
        return Resultado<int>.Sucesso(origem.Count);
    }

    // ---------- Aplicação ----------

    public async Task<Resultado<AplicacaoResultado>> AplicarAsync(Guid coachId, Guid planId, IReadOnlyCollection<Guid> atletaIds,
        IReadOnlyCollection<Guid> grupoIds, DateOnly dataInicio, CancellationToken ct = default)
    {
        var p = await db.TrainingPlans.AsNoTracking().Include(x => x.Itens).FirstOrDefaultAsync(x => x.Id == planId && x.CoachId == coachId, ct);
        if (p is null) return Resultado<AplicacaoResultado>.NaoEncontrado();
        var atletas = await prescricao.ExpandirDestinatariosAsync(coachId, atletaIds, grupoIds, ct);
        if (atletas is null) return Resultado<AplicacaoResultado>.NaoEncontrado();
        if (atletas.Count == 0) return Resultado<AplicacaoResultado>.Invalido("Escolha pelo menos um atleta ou grupo (com atletas ativos).");

        var itens = PlanDates.Expandir(dataInicio, p.NumeroSemanas, p.Itens, i => i.Semana, i => i.DiaSemana, i => i.Ordem);
        if (itens.Count == 0)
            return Resultado<AplicacaoResultado>.Invalido(p.Itens.Count == 0
                ? "O plano ainda não tem treinos."
                : "Nenhum treino do plano cai a partir desta data.");
        if (itens.Count * atletas.Count > PrescriptionService.MaxTreinosPorOperacao)
            return Resultado<AplicacaoResultado>.Invalido("Treinos demais de uma vez: aplique para menos atletas por vez.");

        var aplicacoes = atletas.Select(a => new PlanAssignment { PlanId = p.Id, AthleteId = a, CoachId = coachId, DataInicio = dataInicio }).ToList();
        db.PlanAssignments.AddRange(aplicacoes); // gravados junto com os treinos no SaveChanges do PrescreverAsync
        var rascunhos = (from a in aplicacoes
                         from x in itens
                         select new RascunhoTreino(a.AthleteId, x.Data, ConteudoTreino.De(x.Item), x.Item.TemplateId, null, a.Id)).ToList();

        var r = await prescricao.PrescreverAsync(coachId, rascunhos, null, ct);
        if (!r.Ok)
        {
            foreach (var a in aplicacoes) db.Entry(a).State = EntityState.Detached;
            return new(r.Status, null, r.Erros, r.Avisos);
        }
        var pulados = p.Itens.Count(i => i.Semana >= 1 && i.Semana <= p.NumeroSemanas) - itens.Count;
        return Resultado<AplicacaoResultado>.Sucesso(new AplicacaoResultado(atletas.Count, r.Valor!.Count, pulados), r.Avisos);
    }

    public async Task<IReadOnlyList<AplicacaoResumo>> AplicacoesAsync(Guid coachId, Guid planId, CancellationToken ct = default)
    {
        var ativos = access.ActiveAthleteIds(coachId);
        var lista = await db.PlanAssignments.AsNoTracking()
            .Where(a => a.PlanId == planId && a.CoachId == coachId && ativos.Contains(a.AthleteId))
            .OrderByDescending(a => a.CriadoEm)
            .Select(a => new
            {
                Aplicacao = a,
                Nome = db.Users.Where(u => u.Id == a.AthleteId).Select(u => u.Nome).FirstOrDefault(),
                Total = db.ScheduledWorkouts.Count(w => w.PlanAssignmentId == a.Id),
                Planejados = db.ScheduledWorkouts.Count(w => w.PlanAssignmentId == a.Id && w.Status == WorkoutStatus.Planned),
            })
            .ToListAsync(ct);
        return lista.Select(x => new AplicacaoResumo(x.Aplicacao, x.Nome ?? "", x.Total, x.Planejados)).ToList();
    }

    public async Task<Resultado<DesfazerResultado>> DesfazerAplicacaoAsync(Guid coachId, Guid assignmentId, CancellationToken ct = default)
    {
        var a = await db.PlanAssignments.FirstOrDefaultAsync(x => x.Id == assignmentId && x.CoachId == coachId, ct);
        if (a is null || !await access.IsActiveCoachOfAsync(coachId, a.AthleteId, ct)) return Resultado<DesfazerResultado>.NaoEncontrado();

        var treinos = await db.ScheduledWorkouts.Where(w => w.PlanAssignmentId == a.Id && w.CoachId == coachId).ToListAsync(ct);
        var remover = treinos.Where(w => w.Status == WorkoutStatus.Planned).ToList();
        db.ScheduledWorkouts.RemoveRange(remover);
        var mantidos = treinos.Count - remover.Count;
        if (mantidos == 0) db.PlanAssignments.Remove(a);
        await db.SaveChangesAsync(ct);
        if (remover.Count > 0) await notifier.TreinosRemovidosAsync(coachId, remover, ct);
        return Resultado<DesfazerResultado>.Sucesso(new DesfazerResultado(remover.Count, mantidos));
    }

    // ---------- Auxiliares ----------

    /// <summary>Valida e aplica os dados do plano. Puro.</summary>
    public static List<string> Aplicar(TrainingPlan p, PlanoForm f)
    {
        var erros = new List<string>();
        var nome = f.Nome?.Trim();
        if (string.IsNullOrEmpty(nome)) erros.Add("Dê um nome ao plano.");
        else if (nome.Length > 120) erros.Add("Nome muito longo (máximo 120 caracteres).");
        if (f.NumeroSemanas is < 1 or > IPlansService.MaxSemanas) erros.Add($"O plano deve ter de 1 a {IPlansService.MaxSemanas} semanas.");
        if (f.Descricao?.Length > 4000) erros.Add("Descrição muito longa.");
        if (f.Objetivo?.Trim().Length > 200) erros.Add("Objetivo muito longo (máximo 200 caracteres).");
        var tags = (f.Tags ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.ToLowerInvariant()).Distinct().ToList();
        if (tags.Count > 20 || tags.Any(t => t.Length > 40)) erros.Add("Tags demais ou muito longas.");
        if (erros.Count > 0) return erros;

        p.Nome = nome!;
        p.Descricao = string.IsNullOrWhiteSpace(f.Descricao) ? null : f.Descricao.Trim();
        p.Objetivo = string.IsNullOrWhiteSpace(f.Objetivo) ? null : f.Objetivo.Trim();
        p.NumeroSemanas = f.NumeroSemanas;
        p.Tags = tags;
        return erros;
    }

    /// <summary>Monta o conteúdo de um item avulso: um passo principal com duração/distância e zona. Puro.</summary>
    public static ConteudoTreino ConteudoAvulso(ItemAvulsoForm f, UnidadeDistancia unidade, List<string> erros)
    {
        var nome = f.Nome?.Trim();
        if (string.IsNullOrEmpty(nome)) nome = TiposTreino.Rotulo(f.Tipo);
        var duracao = new DuracaoPasso { Tipo = TipoDuracao.Livre };
        if (!string.IsNullOrWhiteSpace(f.Duracao))
        {
            if (f.DuracaoTipo == TipoDuracao.Distancia)
            {
                if (UnitFormatter.TryParseDistancia(f.Duracao, unidade, out var m) && m > 0) duracao = new() { Tipo = TipoDuracao.Distancia, Valor = m };
                else erros.Add("Distância inválida (ex.: 8 ou 800 m).");
            }
            else
            {
                if (UnitFormatter.TryParseDuracao(f.Duracao, out var s) && s > 0) duracao = new() { Tipo = TipoDuracao.Tempo, Valor = s };
                else erros.Add("Duração inválida (ex.: 45:00).");
            }
        }
        var modalidade = TiposTreino.ModalidadeDe(f.Tipo, f.Modalidade);
        var alvo = new AlvoPasso { Tipo = TipoAlvo.Livre };
        if (!string.IsNullOrWhiteSpace(f.Zona))
        {
            var z = f.Zona.Trim().ToUpperInvariant().Replace(" ", "");
            if (EstruturaValidator.ZonaValida(z, modalidade)) alvo = new() { Tipo = TipoAlvo.Zona, Valor = z };
            else erros.Add($"Zona inválida (ex.: Z2 ou Z1-Z2, até Z{ModalidadeInfo.ZonaMaxima(modalidade)}).");
        }
        var estrutura = new EstruturaTreino
        {
            Observacoes = string.IsNullOrWhiteSpace(f.Observacoes) ? null : f.Observacoes.Trim(),
        };
        if (modalidade == Modalidade.Fortalecimento)
        {
            // Força não tem distância nem zona: um bloco por tempo (ou livre); os exercícios ficam no editor completo.
            if (duracao.Tipo == TipoDuracao.Distancia) erros.Add("Treino de força não tem distância: informe o tempo.");
            if (alvo.Tipo == TipoAlvo.Zona) erros.Add("Zona não se aplica a treino de força.");
            estrutura.Passos.Add(new PassoTreino { Tipo = TipoPasso.Outro, Duracao = duracao, Alvo = new() { Tipo = TipoAlvo.Livre } });
        }
        else if (f.Tipo != TipoTreino.Descanso)
            estrutura.Passos.Add(new PassoTreino
            {
                Tipo = f.Tipo == TipoTreino.Fortalecimento ? TipoPasso.Exercicio : TipoPasso.Corrida, // "Pedal" no ciclismo
                Duracao = duracao,
                Alvo = alvo,
            });
        return new ConteudoTreino(nome, f.Tipo, null, estrutura, modalidade);
    }

    private List<string> ValidarConteudo(ConteudoTreino c)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(c.Nome)) erros.Add("Dê um nome ao treino.");
        else if (c.Nome.Trim().Length > 120) erros.Add("Nome muito longo (máximo 120 caracteres).");
        if (!modalidades.TipoValido(c.Modalidade, c.Tipo)) erros.Add("Tipo de treino não disponível para esta modalidade.");
        erros.AddRange(EstruturaValidator.Validar(c.Estrutura, c.Modalidade));
        return erros;
    }

    private static string Cortar(string s, int max) => s.Length <= max ? s : s[..max];
}
