using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Goals;

/// <summary>Campos do formulário de prova/objetivo (texto livre lido com UnitFormatter na unidade de quem edita).</summary>
public class GoalForm
{
    public GoalTipo Tipo { get; set; } = GoalTipo.Prova;
    public ModalidadeProva Modalidade { get; set; } = ModalidadeProva.Corrida;
    public string? Nome { get; set; }
    /// <summary>yyyy-MM-dd.</summary>
    public string? Data { get; set; }
    /// <summary>"21,1" (na unidade do usuário) ou "800 m".</summary>
    public string? Distancia { get; set; }
    /// <summary>"1:55:00" ou "45:00".</summary>
    public string? TempoAlvo { get; set; }
    public string? Local { get; set; }
    public GoalPrioridade Prioridade { get; set; } = GoalPrioridade.B;
    public string? ResultadoTempo { get; set; }
    public string? ResultadoComentario { get; set; }

    public static GoalForm De(AthleteGoal g, UnidadeDistancia unidade) => new()
    {
        Tipo = g.Tipo,
        Modalidade = g.Modalidade,
        Nome = g.Nome,
        Data = g.Data is DateOnly d ? d.ToString("yyyy-MM-dd") : null,
        Distancia = g.DistanciaM is int m ? UnitFormatter.FormatarDistancia(m, unidade) : null,
        TempoAlvo = g.TempoAlvoSeg is int s ? UnitFormatter.FormatarDuracao(s) : null,
        Local = g.Local,
        Prioridade = g.Prioridade,
        ResultadoTempo = g.Resultado?.TempoSeg is int r ? UnitFormatter.FormatarDuracao(r) : null,
        ResultadoComentario = g.Resultado?.Comentario,
    };
}

/// <summary>Prova/objetivo na lista, com o nome de quem cadastrou.</summary>
public sealed record GoalItem(AthleteGoal Goal, string CriadoPorNome);

/// <summary>Prova de um atleta do treinador (painel "provas próximas").</summary>
public sealed record ProvaDoAtleta(AthleteGoal Goal, string NomeAtleta);

/// <summary>
/// Provas e objetivos (§4.4). Cadastrados pelo atleta e por qualquer treinador com vínculo ativo
/// (<see cref="ICoachingAccess.CanManageGoalsAsync"/>); compartilhados entre os treinadores; <c>CriadoPorId</c> registra quem criou.
/// <see cref="ResultadoStatus.NaoEncontrado"/> = não existe ou sem permissão → 404.
/// </summary>
public interface IGoalsService
{
    /// <summary>Provas e objetivos do atleta (null = sem permissão).</summary>
    Task<IReadOnlyList<GoalItem>?> ListarAsync(Guid viewerId, Guid athleteId, CancellationToken ct = default);

    /// <summary>Provas com data no período (calendário). Não checa permissão: chame depois de autorizar.</summary>
    Task<IReadOnlyList<AthleteGoal>> NoPeriodoAsync(Guid athleteId, DateOnly de, DateOnly ate, CancellationToken ct = default);

    /// <summary>Próxima prova (Tipo = Prova) a partir de <paramref name="hoje"/>. Não checa permissão.</summary>
    Task<AthleteGoal?> ProximaProvaAsync(Guid athleteId, DateOnly hoje, CancellationToken ct = default);

    /// <summary>Provas dos atletas ativos do treinador entre hoje e hoje + dias.</summary>
    Task<IReadOnlyList<ProvaDoAtleta>> ProvasProximasDoTreinadorAsync(Guid coachId, DateOnly hoje, int dias, CancellationToken ct = default);

    Task<AthleteGoal?> ObterAsync(Guid viewerId, Guid goalId, CancellationToken ct = default);
    Task<Resultado<AthleteGoal>> CriarAsync(Guid viewerId, Guid athleteId, GoalForm form, UnidadeDistancia unidade, CancellationToken ct = default);
    Task<Resultado<AthleteGoal>> AtualizarAsync(Guid viewerId, Guid goalId, GoalForm form, UnidadeDistancia unidade, CancellationToken ct = default);
    Task<Resultado<bool>> ExcluirAsync(Guid viewerId, Guid goalId, CancellationToken ct = default);
}

public sealed class GoalsService(AppDbContext db, ICoachingAccess access) : IGoalsService
{
    public async Task<IReadOnlyList<GoalItem>?> ListarAsync(Guid viewerId, Guid athleteId, CancellationToken ct = default)
    {
        if (!await access.CanViewAthleteDataAsync(viewerId, athleteId, ct)) return null;
        var lista = await db.AthleteGoals.AsNoTracking()
            .Where(g => g.AthleteId == athleteId)
            .Select(g => new { Goal = g, Nome = db.Users.Where(u => u.Id == g.CriadoPorId).Select(u => u.Nome).FirstOrDefault() })
            .ToListAsync(ct);
        // Futuras primeiro (mais próximas no topo), depois sem data, depois passadas (mais recentes primeiro).
        return lista
            .OrderBy(x => x.Goal.Data is null ? 1 : 0)
            .ThenBy(x => x.Goal.Data)
            .Select(x => new GoalItem(x.Goal, x.Nome ?? ""))
            .ToList();
    }

    public async Task<IReadOnlyList<AthleteGoal>> NoPeriodoAsync(Guid athleteId, DateOnly de, DateOnly ate, CancellationToken ct = default) =>
        await db.AthleteGoals.AsNoTracking()
            .Where(g => g.AthleteId == athleteId && g.Data != null && g.Data >= de && g.Data <= ate)
            .OrderBy(g => g.Data).ToListAsync(ct);

    public Task<AthleteGoal?> ProximaProvaAsync(Guid athleteId, DateOnly hoje, CancellationToken ct = default) =>
        db.AthleteGoals.AsNoTracking()
            .Where(g => g.AthleteId == athleteId && g.Tipo == GoalTipo.Prova && g.Data != null && g.Data >= hoje)
            .OrderBy(g => g.Data).ThenBy(g => g.Prioridade)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<ProvaDoAtleta>> ProvasProximasDoTreinadorAsync(Guid coachId, DateOnly hoje, int dias, CancellationToken ct = default)
    {
        var ativos = access.ActiveAthleteIds(coachId);
        var ate = hoje.AddDays(dias);
        var lista = await db.AthleteGoals.AsNoTracking()
            .Where(g => ativos.Contains(g.AthleteId) && g.Tipo == GoalTipo.Prova && g.Data != null && g.Data >= hoje && g.Data <= ate)
            .OrderBy(g => g.Data)
            .Select(g => new { Goal = g, g.Athlete.Nome })
            .Take(20)
            .ToListAsync(ct);
        return lista.Select(x => new ProvaDoAtleta(x.Goal, x.Nome)).ToList();
    }

    public async Task<AthleteGoal?> ObterAsync(Guid viewerId, Guid goalId, CancellationToken ct = default)
    {
        var g = await db.AthleteGoals.FirstOrDefaultAsync(x => x.Id == goalId, ct);
        return g is not null && await access.CanManageGoalsAsync(viewerId, g.AthleteId, ct) ? g : null;
    }

    public async Task<Resultado<AthleteGoal>> CriarAsync(Guid viewerId, Guid athleteId, GoalForm form, UnidadeDistancia unidade, CancellationToken ct = default)
    {
        if (!await access.CanManageGoalsAsync(viewerId, athleteId, ct)) return Resultado<AthleteGoal>.NaoEncontrado();
        var g = new AthleteGoal { AthleteId = athleteId, CriadoPorId = viewerId };
        var erros = Aplicar(g, form, unidade);
        if (erros.Count > 0) return Resultado<AthleteGoal>.Invalido(erros);
        db.AthleteGoals.Add(g);
        await db.SaveChangesAsync(ct);
        return Resultado<AthleteGoal>.Sucesso(g);
    }

    public async Task<Resultado<AthleteGoal>> AtualizarAsync(Guid viewerId, Guid goalId, GoalForm form, UnidadeDistancia unidade, CancellationToken ct = default)
    {
        var g = await ObterAsync(viewerId, goalId, ct);
        if (g is null) return Resultado<AthleteGoal>.NaoEncontrado();
        var erros = Aplicar(g, form, unidade);
        if (erros.Count > 0) return Resultado<AthleteGoal>.Invalido(erros); // Aplicar só altera a entidade se não houver erros
        await db.SaveChangesAsync(ct);
        return Resultado<AthleteGoal>.Sucesso(g);
    }

    public async Task<Resultado<bool>> ExcluirAsync(Guid viewerId, Guid goalId, CancellationToken ct = default)
    {
        var g = await ObterAsync(viewerId, goalId, ct);
        if (g is null) return Resultado<bool>.NaoEncontrado();
        db.AthleteGoals.Remove(g);
        await db.SaveChangesAsync(ct);
        return Resultado<bool>.Sucesso(true);
    }

    /// <summary>Valida o formulário e aplica na entidade. Puro (sem banco).</summary>
    public static List<string> Aplicar(AthleteGoal g, GoalForm f, UnidadeDistancia unidade)
    {
        var erros = new List<string>();
        var nome = f.Nome?.Trim();
        if (string.IsNullOrEmpty(nome)) erros.Add("Dê um nome para a prova ou objetivo.");
        else if (nome.Length > 150) erros.Add("Nome muito longo (máximo 150 caracteres).");
        if (!Enum.IsDefined(f.Tipo)) erros.Add("Tipo inválido.");
        if (!Enum.IsDefined(f.Modalidade)) erros.Add("Modalidade inválida.");
        if (!Enum.IsDefined(f.Prioridade)) erros.Add("Prioridade inválida.");

        DateOnly? data = null;
        if (!string.IsNullOrWhiteSpace(f.Data))
        {
            if (Prescription.Datas.TryLer(f.Data, out var d)) data = d;
            else erros.Add("Data inválida.");
        }
        if (f.Tipo == GoalTipo.Prova && data is null) erros.Add("Informe a data da prova.");

        int? distancia = null;
        if (!string.IsNullOrWhiteSpace(f.Distancia))
        {
            if (UnitFormatter.TryParseDistancia(f.Distancia, unidade, out var m) && m > 0 && m <= 1_000_000) distancia = m;
            else erros.Add("Distância inválida (ex.: 21,1 ou 800 m).");
        }

        int? Tempo(string? texto, string campo)
        {
            if (string.IsNullOrWhiteSpace(texto)) return null;
            if (UnitFormatter.TryParseDuracao(texto, out var s) && s > 0) return s;
            erros.Add($"{campo} inválido (ex.: 1:55:00).");
            return null;
        }
        var alvo = Tempo(f.TempoAlvo, "Tempo alvo");
        var resultado = Tempo(f.ResultadoTempo, "Tempo do resultado");

        var local = f.Local?.Trim();
        if (local?.Length > 150) erros.Add("Local muito longo (máximo 150 caracteres).");
        var comentario = f.ResultadoComentario?.Trim();
        if (comentario?.Length > 2000) erros.Add("Comentário muito longo (máximo 2000 caracteres).");
        if (erros.Count > 0) return erros;

        g.Tipo = f.Tipo;
        g.Modalidade = f.Modalidade;
        g.Nome = nome!;
        g.Data = data;
        g.DistanciaM = distancia;
        g.TempoAlvoSeg = alvo;
        g.Local = string.IsNullOrEmpty(local) ? null : local;
        g.Prioridade = f.Prioridade;
        g.Resultado = resultado is null && string.IsNullOrEmpty(comentario)
            ? null
            : new GoalResultado { TempoSeg = resultado, Comentario = string.IsNullOrEmpty(comentario) ? null : comentario };
        return erros;
    }

    public static string Rotulo(ModalidadeProva m) => m switch
    {
        ModalidadeProva.Natacao => "Natação",
        _ => m.ToString(),
    };
}
