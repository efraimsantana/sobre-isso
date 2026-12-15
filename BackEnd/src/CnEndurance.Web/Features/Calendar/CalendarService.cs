using System.Globalization;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Goals;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Calendar;

/// <summary>
/// Evento no formato do FullCalendar (serializado em camelCase). Treinos de OUTROS treinadores (quando quem vê é um
/// treinador) só trazem o resumo — tipo, duração/distância estimada e status — nunca nome, nota, execução ou fotos (§4.7 d).
/// </summary>
public sealed record EventoCalendario(
    string Id,
    string Title,
    string Start,
    bool AllDay,
    string BackgroundColor,
    string BorderColor,
    string TextColor,
    bool StartEditable,
    IReadOnlyList<string> ClassNames,
    EventoProps ExtendedProps);

/// <param name="Kind">"treino" ou "prova".</param>
/// <param name="Proprio">Treino prescrito por quem vê (treinador) — pode editar/arrastar se Planned.</param>
/// <param name="Resumo">Treino visto só em resumo (de outro treinador, somente leitura).</param>
/// <param name="Conflito">Mais de um treinador com treino neste dia (§4.7 d).</param>
public sealed record EventoProps(
    string Kind,
    Guid? WorkoutId = null,
    Guid? GoalId = null,
    string? Tipo = null,
    string? Status = null,
    string? StatusIcone = null,
    string? Treinador = null,
    string? CorTreinador = null,
    bool Proprio = false,
    bool Resumo = false,
    string? Estimativa = null,
    bool Conflito = false,
    string? Prioridade = null);

/// <summary>Detalhe de um treino aberto no calendário (já autorizado).</summary>
/// <param name="Detalhes">Quem vê pode ver o conteúdo completo (atleta dono ou treinador que prescreveu).</param>
/// <param name="PodeEditar">Treinador que prescreveu, vínculo ativo, treino ainda Planned.</param>
public sealed record DetalheTreino(
    ScheduledWorkout Treino,
    string NomeTreinador,
    string CorTreinador,
    bool Detalhes,
    bool PodeEditar,
    bool EhAtleta,
    bool TemExecucao,
    EstruturaView? Estrutura,
    string? Estimativa);

public interface ICalendarService
{
    /// <summary>Máximo de dias por consulta de eventos.</summary>
    const int MaxDias = 124;

    /// <summary>
    /// Treinos e provas do atleta no período [de, ate]. Null = sem permissão (atleta só vê os seus; treinador precisa
    /// de vínculo ativo) → 404.
    /// </summary>
    Task<IReadOnlyList<EventoCalendario>?> EventosAsync(Guid viewerId, Guid athleteId, DateOnly de, DateOnly ate,
        UnidadeDistancia unidade, CancellationToken ct = default);

    /// <summary>Detalhe do treino para quem pode ao menos ver o resumo; null → 404.</summary>
    Task<DetalheTreino?> DetalheAsync(Guid viewerId, Guid workoutId, UnidadeDistancia unidade, CancellationToken ct = default);
}

public sealed class CalendarService(
    AppDbContext db,
    ICoachingAccess access,
    IPrescriptionService prescricao,
    IGoalsService goals,
    IWorkoutStructureViewService estruturas) : ICalendarService
{
    public async Task<IReadOnlyList<EventoCalendario>?> EventosAsync(Guid viewerId, Guid athleteId, DateOnly de, DateOnly ate,
        UnidadeDistancia unidade, CancellationToken ct = default)
    {
        if (ate < de) (de, ate) = (ate, de);
        if (ate.DayNumber - de.DayNumber > ICalendarService.MaxDias) ate = de.AddDays(ICalendarService.MaxDias);

        // ListarDoAtletaAsync já aplica CanViewAthleteDataAsync (atleta ou treinador ativo).
        var treinos = await prescricao.ListarDoAtletaAsync(viewerId, athleteId, de, ate, ct);
        if (treinos is null) return null;
        var ehAtleta = viewerId == athleteId;

        var diasComConflito = treinos
            .GroupBy(t => t.Treino.Data)
            .Where(g => g.Select(t => t.Treino.CoachId).Distinct().Count() > 1)
            .Select(g => g.Key)
            .ToHashSet();

        var eventos = new List<EventoCalendario>(treinos.Count);
        foreach (var item in treinos)
        {
            var t = item.Treino;
            var completo = ehAtleta || item.Proprio;
            var cor = TiposTreino.Cor(t.Tipo);
            var classes = new List<string> { "cn-fc-treino", "cn-fc-" + t.Status.ToString().ToLowerInvariant() };
            if (!completo) classes.Add("cn-fc-resumo");
            var conflito = diasComConflito.Contains(t.Data);
            if (conflito) classes.Add("cn-fc-conflito");

            eventos.Add(new EventoCalendario(
                Id: t.Id.ToString(),
                Title: completo ? t.Nome : TiposTreino.Rotulo(t.Tipo),
                Start: Iso(t.Data),
                AllDay: true,
                BackgroundColor: cor,
                BorderColor: cor,
                TextColor: CorTexto(cor),
                StartEditable: item.Proprio && !ehAtleta && t.Status == WorkoutStatus.Planned,
                ClassNames: classes,
                ExtendedProps: new EventoProps(
                    Kind: "treino",
                    WorkoutId: t.Id,
                    Tipo: TiposTreino.Rotulo(t.Tipo),
                    Status: StatusRotulo(t.Status),
                    StatusIcone: StatusIcone(t.Status),
                    Treinador: item.Proprio && !ehAtleta ? "Você" : item.NomeTreinador,
                    CorTreinador: item.CorTreinador,
                    Proprio: item.Proprio && !ehAtleta,
                    Resumo: !completo,
                    Estimativa: WorkoutEstimator.Estimar(t.Estrutura).Texto(unidade),
                    Conflito: conflito)));
        }

        foreach (var g in await goals.NoPeriodoAsync(athleteId, de, ate, ct))
        {
            var prova = g.Tipo == GoalTipo.Prova;
            var cor = prova ? "#FD5602" : "#2A2A2A";
            var titulo = (prova ? "🏁 " : "🎯 ") + g.Nome
                + (g.DistanciaM is int m ? " · " + UnitFormatter.FormatarDistancia(m, unidade) : "");
            eventos.Add(new EventoCalendario(
                Id: "prova-" + g.Id,
                Title: titulo,
                Start: Iso(g.Data!.Value),
                AllDay: true,
                BackgroundColor: cor,
                BorderColor: "#FD5602",
                TextColor: prova ? "#0A0A0A" : "#F5F5F5",
                StartEditable: false,
                // As cores acima são o fallback; calendar.css repinta pelas classes com os tokens do tema.
                ClassNames: ["cn-fc-prova", prova ? "cn-fc-prova-alvo" : "cn-fc-meta", "cn-fc-prioridade-" + g.Prioridade.ToString().ToLowerInvariant()],
                ExtendedProps: new EventoProps(Kind: "prova", GoalId: g.Id, Prioridade: g.Prioridade.ToString())));
        }
        return eventos;
    }

    public async Task<DetalheTreino?> DetalheAsync(Guid viewerId, Guid workoutId, UnidadeDistancia unidade, CancellationToken ct = default)
    {
        var w = await db.ScheduledWorkouts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == workoutId, ct);
        if (w is null || !await access.CanViewWorkoutSummaryAsync(viewerId, w, ct)) return null;

        var detalhes = await access.CanViewWorkoutDetailsAsync(viewerId, w, ct);
        var podeEditar = w.Status == WorkoutStatus.Planned && await access.CanEditWorkoutAsync(viewerId, w, ct);
        var treinador = await db.Users.AsNoTracking().Where(u => u.Id == w.CoachId)
            .Select(u => new { u.Nome, Cor = u.CoachProfile != null ? u.CoachProfile.CorNoCalendario : null })
            .FirstAsync(ct);
        var temExecucao = detalhes && await db.WorkoutExecutions.AnyAsync(e => e.ScheduledWorkoutId == w.Id, ct);
        var estrutura = detalhes ? await estruturas.ParaTreinoAsync(w, unidade, ct) : null;

        if (!detalhes)
        {
            // Resumo: some com tudo que não é tipo/duração/status (§4.7 d).
            w.Nome = TiposTreino.Rotulo(w.Tipo);
            w.Descricao = null;
            w.NotaDoTreinador = null;
        }
        return new DetalheTreino(w, treinador.Nome, treinador.Cor ?? "#FD5602", detalhes, podeEditar,
            viewerId == w.AthleteId, temExecucao, estrutura,
            (estrutura?.Estimativa ?? WorkoutEstimator.Estimar(w.Estrutura)).Texto(unidade));
    }

    public static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string StatusRotulo(WorkoutStatus s) => s switch
    {
        WorkoutStatus.Completed => "Concluído",
        WorkoutStatus.Partial => "Parcial",
        WorkoutStatus.Skipped => "Não realizado",
        _ => "Planejado",
    };

    /// <summary>Ícone + cor por acessibilidade (§11.3): ✓ verde, ◐ âmbar, ✕ vermelho; planejado = contorno.</summary>
    public static string StatusIcone(WorkoutStatus s) => s switch
    {
        WorkoutStatus.Completed => "✓",
        WorkoutStatus.Partial => "◐",
        WorkoutStatus.Skipped => "✕",
        _ => "○",
    };

    /// <summary>Texto preto ou branco conforme a luminância da cor de fundo (#RRGGBB).</summary>
    public static string CorTexto(string hex)
    {
        if (hex.Length != 7 || hex[0] != '#'
            || !int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
            return "#F5F5F5";
        double Canal(int c)
        {
            var v = c / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }
        var l = 0.2126 * Canal(rgb >> 16 & 0xFF) + 0.7152 * Canal(rgb >> 8 & 0xFF) + 0.0722 * Canal(rgb & 0xFF);
        // Contraste com preto (#0A0A0A ≈ 0.003) vs. branco: escolhe o maior.
        var comPreto = (l + 0.05) / 0.053;
        var comBranco = 1.05 / (l + 0.05);
        return comPreto >= comBranco ? "#0A0A0A" : "#FFFFFF";
    }
}
