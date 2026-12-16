using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Calendar;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Calendar;

/// <summary>
/// /calendario — FullCalendar com treinos e provas.
/// <list type="bullet">
/// <item>Atleta: o próprio calendário (todos os treinadores, cor e nome de cada um).</item>
/// <item>Treinador: <c>?atleta={id}</c> (vínculo ativo, senão 404) — calendário completo do atleta; treinos de outros
/// treinadores resumidos e somente leitura. Sem atleta no modo treinador → escolher o atleta.</item>
/// <item><c>?data=yyyy-MM-dd</c> abre o calendário nessa data (links das notificações).</item>
/// </list>
/// Handlers: <c>Eventos</c> (JSON do FullCalendar), <c>Detalhe</c> (partial htmx), <c>Remarcar</c> (arrastar, JSON),
/// <c>Duplicar</c> e <c>Excluir</c> — só quem criou o treino, via IPrescriptionService com o id de quem está logado:
/// o treinador que prescreveu ou o atleta no treino próprio (CoachId == AthleteId). Atleta em treino do treinador e
/// treinador em treino próprio do atleta → 404 (a regra está em <see cref="ICoachingAccess.CanEditWorkoutAsync"/>).
/// Clique num dia: treinador → prescrever para o atleta; atleta → <see cref="MeusTreinosRoutes.Novo"/>.
/// </summary>
public class IndexModel(
    ICalendarService calendario,
    IPrescriptionService prescricao,
    ICoachingAccess access,
    ICurrentUser currentUser,
    AppDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? Atleta { get; set; }
    [BindProperty(SupportsGet = true)] public string? Data { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public Guid? AthleteId { get; private set; }
    public bool VisaoTreinador { get; private set; }
    public string NomeAtleta { get; private set; } = "";
    public DateOnly DataInicial { get; private set; }
    public IReadOnlyList<ConsultasTreinador.AtletaOpcao> Atletas { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var me = currentUser.Id;
        DataInicial = Datas.TryLer(Data, out var d) ? d : Datas.Hoje();
        if (Atleta is Guid a && a != me)
        {
            if (!await access.IsActiveCoachOfAsync(me, a, ct)) return NotFound();
            AthleteId = a;
            VisaoTreinador = true;
            NomeAtleta = await ConsultasTreinador.NomeAsync(db, a, ct) ?? "";
        }
        else if (currentUser.Modo == ModoUso.Treinador)
        {
            Atletas = await ConsultasTreinador.AtletasAtivosAsync(db, access, me, ct);
        }
        else
        {
            AthleteId = me;
        }
        return Page();
    }

    /// <summary>GET /calendario?handler=Eventos&amp;atleta=&amp;start=&amp;end= — formato de eventos do FullCalendar.</summary>
    public async Task<IActionResult> OnGetEventosAsync(Guid? atleta, string? start, string? end, CancellationToken ct)
    {
        if (!TryDia(start, out var de) || !TryDia(end, out var fimExclusivo)) return BadRequest();
        var eventos = await calendario.EventosAsync(currentUser.Id, atleta ?? currentUser.Id, de, fimExclusivo.AddDays(-1), currentUser.Unidade, ct);
        return eventos is null ? NotFound() : new JsonResult(eventos);
    }

    /// <summary>GET /calendario?handler=Detalhe&amp;id= — conteúdo do modal do treino.</summary>
    public async Task<IActionResult> OnGetDetalheAsync(Guid id, CancellationToken ct)
    {
        var detalhe = await calendario.DetalheAsync(currentUser.Id, id, currentUser.Unidade, ct);
        return detalhe is null ? NotFound() : Partial("_CalendarDetail", detalhe);
    }

    /// <summary>POST ?handler=Remarcar (arrastar): JSON { ok, erros, avisos }. Só quem criou o treino; senão 404.</summary>
    public async Task<IActionResult> OnPostRemarcarAsync(Guid workoutId, string? data, CancellationToken ct)
    {
        if (!Datas.TryLer(data, out var d)) return new JsonResult(new { ok = false, erros = new[] { "Data inválida." }, avisos = Array.Empty<string>() });
        var r = await prescricao.RemarcarAsync(currentUser.Id, workoutId, d, ct);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        return new JsonResult(new { ok = r.Ok, erros = r.Erros, avisos = r.Avisos });
    }

    public async Task<IActionResult> OnPostDuplicarAsync(Guid workoutId, string? data, CancellationToken ct)
    {
        if (!Datas.TryLer(data, out var d))
        {
            StatusMessage = "Erro: escolha a data da cópia.";
            return Redirect(Voltar(null));
        }
        var r = await prescricao.DuplicarAsync(currentUser.Id, workoutId, d, ct);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        StatusMessage = r.Ok ? $"Treino duplicado para {Datas.Longa(d)}." : "Erro: " + string.Join(" ", r.Erros);
        if (r.Avisos.Count > 0) TempData["Avisos"] = string.Join("\n", r.Avisos);
        return Redirect(Voltar(r.Valor?.AthleteId, d));
    }

    public async Task<IActionResult> OnPostExcluirAsync(Guid workoutId, CancellationToken ct)
    {
        var w = await prescricao.ObterParaEdicaoAsync(currentUser.Id, workoutId, ct);
        if (w is null) return NotFound();
        var (athleteId, data) = (w.AthleteId, w.Data);
        var r = await prescricao.ExcluirAsync(currentUser.Id, workoutId, ct);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        StatusMessage = r.Ok ? "Treino excluído." : "Erro: " + string.Join(" ", r.Erros);
        return Redirect(Voltar(athleteId, data));
    }

    private string Voltar(Guid? athleteId, DateOnly? data = null)
    {
        var q = new List<string>();
        if (athleteId is Guid a && a != currentUser.Id) q.Add("atleta=" + a);
        if (data is DateOnly d) q.Add("data=" + Datas.Iso(d));
        return "/calendario" + (q.Count > 0 ? "?" + string.Join("&", q) : "");
    }

    /// <summary>Aceita "yyyy-MM-dd" ou ISO com hora/fuso (o FullCalendar manda "2026-11-30T00:00:00-03:00").</summary>
    public static bool TryDia(string? texto, out DateOnly dia)
    {
        dia = default;
        return texto is { Length: >= 10 } && Datas.TryLer(texto[..10], out dia);
    }
}
