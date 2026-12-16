using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Goals;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Calendar;

/// <summary>Treino na tela Hoje do atleta (o atleta vê o conteúdo de todos os seus treinos).</summary>
/// <param name="Proprio">Treino que o atleta cadastrou para si (CoachId == AthleteId): ele pode editar enquanto Planned.</param>
public sealed record TreinoDoDia(ScheduledWorkout Treino, string NomeTreinador, string CorTreinador, bool TemExecucao, EstruturaView? Estrutura)
{
    public bool Proprio => Treino.CriadoPeloAtleta;

    /// <summary>"Você" no treino próprio; senão o nome do treinador.</summary>
    public string Autor => Proprio ? "Você" : NomeTreinador;

    /// <summary>Cor do marcador de autor (token neutro no treino próprio).</summary>
    public string CorAutor => Proprio ? CalendarService.CorDoAtleta : CorTreinador;
}

public sealed record HojeAtleta(
    DateOnly Hoje,
    IReadOnlyList<TreinoDoDia> TreinosDeHoje,
    IReadOnlyList<TreinoDoDia> Proximos,
    AthleteGoal? ProximaProva)
{
    public int? DiasParaProva => ProximaProva?.Data is DateOnly d ? d.DayNumber - Hoje.DayNumber : null;
}

/// <summary>Treino do treinador com execução registrada e ainda sem avaliação (treino próprio do atleta não entra).</summary>
public sealed record TreinoAguardandoAvaliacao(Guid WorkoutId, Guid AthleteId, string NomeAtleta, string NomeTreino, DateOnly Data, WorkoutStatus Status);

public sealed record AtletaSemTreino(Guid AthleteId, string Nome);

public sealed record PainelTreinador(
    DateOnly Hoje,
    DateOnly ProximaSemanaInicio,
    IReadOnlyList<TreinoAguardandoAvaliacao> AguardandoAvaliacao,
    IReadOnlyList<AtletaSemTreino> SemTreinoNaProximaSemana,
    IReadOnlyList<ProvaDoAtleta> ProvasProximas);

/// <summary>Consultas da tela Hoje (atleta) e do painel do treinador (§6).</summary>
public interface ITodayService
{
    const int DiasProximos = 7;
    const int DiasProvasProximas = 45;

    Task<HojeAtleta> HojeDoAtletaAsync(Guid athleteId, DateOnly hoje, UnidadeDistancia unidade, CancellationToken ct = default);

    /// <summary>
    /// Painel: treinos aguardando avaliação (do treinador, com execução e sem review, atleta ativo), atletas ativos sem
    /// nenhum treino DESTE treinador na próxima semana (seg–dom) e provas próximas dos atletas. Treinos que o atleta
    /// cadastrou para si (CoachId == AthleteId) não entram em nenhuma das listas.
    /// Solicitações pendentes e alertas de carga vêm de Coaching e Load.
    /// </summary>
    Task<PainelTreinador> PainelAsync(Guid coachId, DateOnly hoje, CancellationToken ct = default);
}

public sealed class TodayService(
    AppDbContext db,
    ICoachingAccess access,
    IGoalsService goals,
    IWorkoutStructureViewService estruturas) : ITodayService
{
    public async Task<HojeAtleta> HojeDoAtletaAsync(Guid athleteId, DateOnly hoje, UnidadeDistancia unidade, CancellationToken ct = default)
    {
        var ate = hoje.AddDays(ITodayService.DiasProximos);
        var lista = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.AthleteId == athleteId && w.Data >= hoje && w.Data <= ate)
            .OrderBy(w => w.Data).ThenBy(w => w.Ordem)
            .Select(w => new
            {
                Treino = w,
                w.Coach.Nome,
                Cor = w.Coach.CoachProfile != null ? w.Coach.CoachProfile.CorNoCalendario : null,
                TemExecucao = db.WorkoutExecutions.Any(e => e.ScheduledWorkoutId == w.Id),
            })
            .ToListAsync(ct);

        var deHoje = lista.Where(x => x.Treino.Data == hoje).ToList();
        var views = await estruturas.ParaTreinosAsync(deHoje.Select(x => x.Treino).ToList(), unidade, ct);
        var hojeLista = deHoje.Select(x => new TreinoDoDia(x.Treino, x.Nome, x.Cor ?? "#FD5602", x.TemExecucao, views.GetValueOrDefault(x.Treino.Id))).ToList();
        var proximos = lista.Where(x => x.Treino.Data > hoje).Take(10)
            .Select(x => new TreinoDoDia(x.Treino, x.Nome, x.Cor ?? "#FD5602", x.TemExecucao, null)).ToList();
        var prova = await goals.ProximaProvaAsync(athleteId, hoje, ct);
        return new HojeAtleta(hoje, hojeLista, proximos, prova);
    }

    public async Task<PainelTreinador> PainelAsync(Guid coachId, DateOnly hoje, CancellationToken ct = default)
    {
        var ativos = access.ActiveAthleteIds(coachId);

        var aguardando = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.CoachId == coachId && w.CoachId != w.AthleteId && ativos.Contains(w.AthleteId)
                        && w.Execution != null && w.Review == null)
            .OrderByDescending(w => w.Data)
            .Take(10)
            .Select(w => new TreinoAguardandoAvaliacao(w.Id, w.AthleteId, w.Athlete.Nome, w.Nome, w.Data, w.Status))
            .ToListAsync(ct);

        var inicio = Datas.InicioDaSemana(hoje).AddDays(7);
        var fim = inicio.AddDays(6);
        var semTreino = await db.Users.AsNoTracking()
            .Where(u => ativos.Contains(u.Id)
                        && !db.ScheduledWorkouts.Any(w => w.AthleteId == u.Id && w.CoachId == coachId && w.Data >= inicio && w.Data <= fim))
            .OrderBy(u => u.Nome)
            .Select(u => new AtletaSemTreino(u.Id, u.Nome))
            .ToListAsync(ct);

        var provas = await goals.ProvasProximasDoTreinadorAsync(coachId, hoje, ITodayService.DiasProvasProximas, ct);
        return new PainelTreinador(hoje, inicio, aguardando, semTreino, provas);
    }
}
