using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Prescription;

/// <summary>
/// /atletas/{athleteId}/treinos — treinos do atleta por período, para o treinador com vínculo ativo.
/// Os próprios treinos com detalhes e ações; os de outros treinadores só resumidos (§4.7 d).
/// (A visualização em calendário é da Fase 3.)
/// </summary>
[Authorize(Policy = Policies.Coach)]
public class WorkoutsModel(
    IPrescriptionService prescricao,
    IWorkoutStructureViewService estruturas,
    IAthleteZonesService zonas,
    ICoachingAccess access,
    ICurrentUser currentUser,
    AppDbContext db) : PageModel
{
    [FromRoute] public Guid AthleteId { get; set; }
    [BindProperty(SupportsGet = true)] public string? De { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public DateOnly Inicio { get; private set; }
    public DateOnly Fim { get; private set; }
    public string NomeAtleta { get; private set; } = "";
    /// <summary>Sem pace de limiar nem FC de corrida. Não avisa quando o período só tem treinos de ciclismo.</summary>
    public bool SemZonas { get; private set; }
    /// <summary>Há treino de ciclismo por potência no período e as zonas de ciclismo do atleta não têm FTP.</summary>
    public bool SemFtp { get; private set; }
    public IReadOnlyList<TreinoListado> Treinos { get; private set; } = [];
    public IReadOnlyDictionary<Guid, EstruturaView> Estruturas { get; private set; } = new Dictionary<Guid, EstruturaView>();

    public const int DiasPorPagina = 14;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await access.IsActiveCoachOfAsync(currentUser.Id, AthleteId)) return NotFound();
        Inicio = Datas.TryLer(De, out var d) ? d : Datas.InicioDaSemana(Datas.Hoje());
        Fim = Inicio.AddDays(DiasPorPagina - 1);
        NomeAtleta = await ConsultasTreinador.NomeAsync(db, AthleteId) ?? "";
        var refs = await zonas.ObterAsync(AthleteId);
        Treinos = await prescricao.ListarDoAtletaAsync(currentUser.Id, AthleteId, Inicio, Fim) ?? [];
        var soCiclismo = Treinos.Count > 0 && Treinos.All(t => t.Treino.Modalidade == Modalidade.Ciclismo);
        SemZonas = !soCiclismo && (refs is null || (refs.PaceLimiarSegKm is null && refs.FcLimiar is null && refs.FcMax is null));
        // Estrutura detalhada só dos treinos que este treinador prescreveu.
        Estruturas = await estruturas.ParaTreinosAsync(Treinos.Where(t => t.Proprio).Select(t => t.Treino).ToList(), currentUser.Unidade);
        SemFtp = Estruturas.Values.Any(e => e.AvisoSemFtp);
        return Page();
    }

    public async Task<IActionResult> OnPostRemarcarAsync(Guid workoutId, string? data) =>
        await AcaoComDataAsync(data, d => prescricao.RemarcarAsync(currentUser.Id, workoutId, d), "Treino remarcado.");

    public async Task<IActionResult> OnPostDuplicarAsync(Guid workoutId, string? data) =>
        await AcaoComDataAsync(data, d => prescricao.DuplicarAsync(currentUser.Id, workoutId, d), "Treino duplicado.");

    public async Task<IActionResult> OnPostExcluirAsync(Guid workoutId)
    {
        var r = await prescricao.ExcluirAsync(currentUser.Id, workoutId);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        StatusMessage = r.Ok ? "Treino excluído." : "Erro: " + string.Join(" ", r.Erros);
        return RedirectToPage(new { athleteId = AthleteId, de = De });
    }

    private async Task<IActionResult> AcaoComDataAsync(string? data, Func<DateOnly, Task<Resultado<ScheduledWorkout>>> acao, string ok)
    {
        if (!Datas.TryLer(data, out var d))
        {
            StatusMessage = "Erro: escolha a data.";
            return RedirectToPage(new { athleteId = AthleteId, de = De });
        }
        var r = await acao(d);
        if (r.Status == ResultadoStatus.NaoEncontrado || (r.Ok && r.Valor!.AthleteId != AthleteId)) return NotFound();
        StatusMessage = r.Ok ? $"{ok} {Datas.Longa(d)}." : "Erro: " + string.Join(" ", r.Erros);
        if (r.Avisos.Count > 0) TempData["Avisos"] = string.Join("\n", r.Avisos);
        return RedirectToPage(new { athleteId = AthleteId, de = De });
    }
}
