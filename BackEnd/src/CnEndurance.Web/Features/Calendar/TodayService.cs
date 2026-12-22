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
    AthleteGoal? ProximaProva,
    ResumoSemana Semana,
    ScheduledWorkout? ProximoDistante = null)
{
    public int? DiasParaProva => ProximaProva?.Data is DateOnly d ? d.DayNumber - Hoje.DayNumber : null;

    /// <summary>Próximo treino depois de hoje: o primeiro da lista de próximos ou, sem nenhum nela, o primeiro além da janela.</summary>
    public ScheduledWorkout? ProximoTreino => Proximos.Count > 0 ? Proximos[0].Treino : ProximoDistante;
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
        var inicioSemana = Datas.InicioDaSemana(hoje);
        var fimSemana = inicioSemana.AddDays(6);
        // Uma consulta cobre a semana corrente (segunda a domingo, resumo) e os próximos 7 dias (listas): fimSemana < ate.
        var lista = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.AthleteId == athleteId && w.Data >= inicioSemana && w.Data <= ate)
            .OrderBy(w => w.Data).ThenBy(w => w.Ordem)
            .Select(w => new
            {
                Treino = w,
                w.Coach.Nome,
                Cor = w.Coach.CoachProfile != null ? w.Coach.CoachProfile.CorNoCalendario : null,
                TemExecucao = db.WorkoutExecutions.Any(e => e.ScheduledWorkoutId == w.Id),
                DistanciaReal = w.Execution != null ? w.Execution.DistanciaRealM : null,
                DuracaoReal = w.Execution != null ? w.Execution.DuracaoRealSeg : null,
            })
            .ToListAsync(ct);

        var daSemana = lista.Where(x => x.Treino.Data >= inicioSemana && x.Treino.Data <= fimSemana).ToList();
        // Estrutura resolvida nas zonas do atleta: a estimativa do cartão de hoje e o planejado do resumo batem.
        var views = await estruturas.ParaTreinosAsync(daSemana.Select(x => x.Treino).ToList(), unidade, ct);
        var semana = ResumoSemanaRegras.Calcular(inicioSemana, daSemana.Select(x => new TreinoNaSemana(
            x.Treino.Tipo, x.Treino.Modalidade, x.Treino.Status,
            views.GetValueOrDefault(x.Treino.Id)?.Estimativa.DistanciaM, x.DistanciaReal,
            views.GetValueOrDefault(x.Treino.Id)?.Estimativa.DuracaoSeg, x.DuracaoReal)));

        var hojeLista = lista.Where(x => x.Treino.Data == hoje)
            .Select(x => new TreinoDoDia(x.Treino, x.Nome, x.Cor ?? "#FD5602", x.TemExecucao, views.GetValueOrDefault(x.Treino.Id))).ToList();
        var proximos = lista.Where(x => x.Treino.Data > hoje && x.Treino.Data <= ate).Take(10)
            .Select(x => new TreinoDoDia(x.Treino, x.Nome, x.Cor ?? "#FD5602", x.TemExecucao, null)).ToList();

        // Nada nos próximos 7 dias: o estado vazio ainda aponta o próximo treino agendado, se houver.
        var distante = proximos.Count > 0 ? null : await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.AthleteId == athleteId && w.Data > ate)
            .OrderBy(w => w.Data).ThenBy(w => w.Ordem)
            .FirstOrDefaultAsync(ct);

        var prova = await goals.ProximaProvaAsync(athleteId, hoje, ct);
        return new HojeAtleta(hoje, hojeLista, proximos, prova, semana, distante);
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
