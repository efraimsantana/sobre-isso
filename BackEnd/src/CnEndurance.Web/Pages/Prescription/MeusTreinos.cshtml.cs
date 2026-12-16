using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Prescription;

/// <summary>
/// /meus-treinos — treinos do atleta logado por período. Os que ele cadastrou (CoachId == AthleteId) têm ações
/// de editar, remarcar, duplicar e excluir; os enviados pelo treinador aparecem identificados e só para leitura.
/// </summary>
[Authorize(Policy = Policies.Athlete)]
public class MeusTreinosModel(
    IPrescriptionService prescricao,
    IWorkoutStructureViewService estruturas,
    ICurrentUser currentUser) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? De { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public DateOnly Inicio { get; private set; }
    public DateOnly Fim { get; private set; }
    public IReadOnlyList<TreinoListado> Treinos { get; private set; } = [];
    public IReadOnlyDictionary<Guid, EstruturaView> Estruturas { get; private set; } = new Dictionary<Guid, EstruturaView>();

    public const int DiasPorPagina = 14;

    public async Task<IActionResult> OnGetAsync()
    {
        var eu = currentUser.Id;
        Inicio = Datas.TryLer(De, out var d) ? d : Datas.InicioDaSemana(Datas.Hoje());
        Fim = Inicio.AddDays(DiasPorPagina - 1);
        Treinos = await prescricao.ListarDoAtletaAsync(eu, eu, Inicio, Fim) ?? [];
        // O atleta vê a estrutura de todos os seus treinos (próprios e do treinador), cada um nas zonas de quem criou.
        Estruturas = await estruturas.ParaTreinosAsync(Treinos.Select(t => t.Treino).ToList(), currentUser.Unidade);
        return Page();
    }

    public Task<IActionResult> OnPostRemarcarAsync(Guid workoutId, string? data) =>
        AcaoComDataAsync(workoutId, data, d => prescricao.RemarcarAsync(currentUser.Id, workoutId, d), "Treino remarcado para");

    public Task<IActionResult> OnPostDuplicarAsync(Guid workoutId, string? data) =>
        AcaoComDataAsync(workoutId, data, d => prescricao.DuplicarAsync(currentUser.Id, workoutId, d), "Treino duplicado para");

    public async Task<IActionResult> OnPostExcluirAsync(Guid workoutId)
    {
        if (!await MeuTreinoProprioAsync(workoutId)) return NotFound();
        var r = await prescricao.ExcluirAsync(currentUser.Id, workoutId);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        StatusMessage = r.Ok ? "Treino excluído." : "Erro: " + string.Join(" ", r.Erros);
        return Voltar();
    }

    private async Task<IActionResult> AcaoComDataAsync(Guid workoutId, string? data, Func<DateOnly, Task<Resultado<ScheduledWorkout>>> acao, string ok)
    {
        if (!await MeuTreinoProprioAsync(workoutId)) return NotFound();
        if (!Datas.TryLer(data, out var d))
        {
            StatusMessage = "Erro: escolha a data.";
            return Voltar();
        }
        var r = await acao(d);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        StatusMessage = r.Ok ? $"{ok} {Datas.Longa(d)}." : "Erro: " + string.Join(" ", r.Erros);
        if (r.Avisos.Count > 0) TempData["Avisos"] = string.Join("\n", r.Avisos);
        return Voltar();
    }

    /// <summary>
    /// Só o treino que o próprio atleta cadastrou. O serviço também deixa um treinador mexer no que prescreveu;
    /// aqui (tela do atleta) isso não vale, nem para quem tem os dois papéis.
    /// </summary>
    private async Task<bool> MeuTreinoProprioAsync(Guid workoutId) =>
        await prescricao.ObterParaEdicaoAsync(currentUser.Id, workoutId) is { CriadoPeloAtleta: true } t && t.AthleteId == currentUser.Id;

    private RedirectResult Voltar() =>
        Redirect(Datas.TryLer(De, out var d) ? $"{MeusTreinosRoutes.Lista}?de={Datas.Iso(d)}" : MeusTreinosRoutes.Lista);
}
