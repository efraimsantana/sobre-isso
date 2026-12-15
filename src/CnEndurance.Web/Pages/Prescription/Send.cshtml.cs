using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using static CnEndurance.Web.Features.Prescription.ConsultasTreinador;

namespace CnEndurance.Web.Pages.Prescription;

/// <summary>/enviar — modelo → atletas/grupos → datas → pré-visualização por atleta → enviar.</summary>
[Authorize(Policy = Policies.Coach)]
public class SendModel(
    IPrescriptionService prescricao,
    ICatalogService catalog,
    ICoachingAccess access,
    ICurrentUser currentUser,
    AppDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? Modelo { get; set; }
    [BindProperty] public List<Guid> Atletas { get; set; } = [];
    [BindProperty] public List<Guid> Grupos { get; set; } = [];
    [BindProperty] public List<string> Datas { get; set; } = [];
    [BindProperty] public string? Nota { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public IReadOnlyList<WorkoutTemplate> Modelos { get; private set; } = [];
    public List<AtletaOpcao> AtletasAtivos { get; private set; } = [];
    public List<GrupoOpcao> GruposDoTreinador { get; private set; } = [];
    public IReadOnlyList<LoteResumo> Lotes { get; private set; } = [];
    public PreviaEnvio? Previa { get; private set; }
    public IReadOnlyList<string> Avisos { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid? atleta = null)
    {
        if (atleta is Guid a) Atletas = [a];
        Datas = [Features.Prescription.Datas.Iso(Features.Prescription.Datas.Hoje().AddDays(1))];
        await CarregarAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostPreviaAsync()
    {
        var pedido = Pedido(out var erros);
        if (pedido is not null)
        {
            var r = await prescricao.PreVisualizarEnvioAsync(currentUser.Id, pedido, currentUser.Unidade);
            if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
            erros.AddRange(r.Erros);
            Previa = r.Valor;
            Avisos = r.Avisos;
        }
        foreach (var e in erros) ModelState.AddModelError(string.Empty, e);
        await CarregarAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostEnviarAsync()
    {
        var pedido = Pedido(out var erros);
        if (pedido is not null)
        {
            var r = await prescricao.EnviarAsync(currentUser.Id, pedido);
            if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
            if (r.Ok)
            {
                StatusMessage = "Treino enviado! Os atletas já veem no calendário.";
                if (r.Avisos.Count > 0) TempData["Avisos"] = string.Join("\n", r.Avisos);
                return RedirectToPage("/Prescription/Batch", new { id = r.Valor!.Id });
            }
            erros.AddRange(r.Erros);
        }
        foreach (var e in erros) ModelState.AddModelError(string.Empty, e);
        await CarregarAsync();
        return Page();
    }

    private PedidoEnvio? Pedido(out List<string> erros)
    {
        erros = [];
        if (Modelo is not Guid modelo) { erros.Add("Escolha o treino do catálogo."); return null; }
        var datas = new List<DateOnly>();
        foreach (var d in Datas.Where(d => !string.IsNullOrWhiteSpace(d)))
        {
            if (Features.Prescription.Datas.TryLer(d, out var data)) datas.Add(data);
            else erros.Add($"Data inválida: {d}.");
        }
        if (erros.Count > 0) return null;
        return new PedidoEnvio(modelo, Atletas, Grupos, datas, Nota);
    }

    private async Task CarregarAsync()
    {
        Modelos = await catalog.ListarAsync(currentUser.Id, new FiltroCatalogo());
        AtletasAtivos = await AtletasAtivosAsync(db, access, currentUser.Id);
        GruposDoTreinador = await GruposAsync(db, access, currentUser.Id);
        Lotes = await prescricao.LotesRecentesAsync(currentUser.Id, 5);
        if (Datas.Count == 0) Datas = [""];
    }
}
