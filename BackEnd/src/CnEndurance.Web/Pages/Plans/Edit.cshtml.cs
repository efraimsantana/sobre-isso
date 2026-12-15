using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Plans;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Plans;

/// <summary>
/// /planos/{id} — editor do plano em grade semana × dia (células trocadas via htmx), dados do plano, cópia de semana
/// dentro do plano e aplicações (com desfazer). Plano de outro treinador → 404.
/// </summary>
[Authorize(Policy = Policies.Coach)]
public class EditModel(IPlansService planos, ICatalogService catalog, ICurrentUser currentUser) : PageModel
{
    [FromRoute] public Guid Id { get; set; }
    [BindProperty] public PlanoForm Input { get; set; } = new();
    [TempData] public string? StatusMessage { get; set; }

    public TrainingPlan Plano { get; private set; } = null!;
    public IReadOnlyList<AplicacaoResumo> Aplicacoes { get; private set; } = [];

    public PlanCellVm Celula(int semana, DayOfWeek dia) =>
        new(Plano.Id, semana, dia, Plano.Itens.Where(i => i.Semana == semana && i.DiaSemana == dia).ToList(), currentUser.Unidade);

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!await CarregarAsync(ct)) return NotFound();
        Input = PlanoForm.De(Plano);
        return Page();
    }

    public async Task<IActionResult> OnPostSalvarAsync(CancellationToken ct)
    {
        var r = await planos.AtualizarAsync(currentUser.Id, Id, Input, ct);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        if (!r.Ok)
        {
            foreach (var e in r.Erros) ModelState.AddModelError(string.Empty, e);
            await CarregarAsync(ct);
            return Page();
        }
        StatusMessage = "Plano salvo.";
        return Redirect($"/planos/{Id}");
    }

    public async Task<IActionResult> OnPostArquivarAsync(bool arquivar, CancellationToken ct)
    {
        var r = await planos.ArquivarAsync(currentUser.Id, Id, arquivar, ct);
        if (!r.Ok) return NotFound();
        StatusMessage = arquivar ? "Plano arquivado." : "Plano reativado.";
        return Redirect($"/planos/{Id}");
    }

    public async Task<IActionResult> OnPostDuplicarAsync(CancellationToken ct)
    {
        var r = await planos.DuplicarAsync(currentUser.Id, Id, ct);
        if (!r.Ok) return NotFound();
        StatusMessage = "Plano duplicado.";
        return Redirect($"/planos/{r.Valor!.Id}");
    }

    public async Task<IActionResult> OnPostCopiarSemanaAsync(int origem, int destino, CancellationToken ct)
    {
        var r = await planos.CopiarSemanaDoPlanoAsync(currentUser.Id, Id, origem, destino, ct);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        StatusMessage = r.Ok ? $"{r.Valor} treino(s) copiados da semana {origem} para a {destino}." : "Erro: " + string.Join(" ", r.Erros);
        return Redirect($"/planos/{Id}#semana-{destino}");
    }

    public async Task<IActionResult> OnPostDesfazerAsync(Guid assignmentId, CancellationToken ct)
    {
        var r = await planos.DesfazerAplicacaoAsync(currentUser.Id, assignmentId, ct);
        if (!r.Ok) return NotFound();
        var (removidos, mantidos) = (r.Valor!.Removidos, r.Valor.Mantidos);
        StatusMessage = mantidos == 0
            ? $"Aplicação desfeita: {removidos} treino(s) removido(s)."
            : $"{removidos} treino(s) removido(s); {mantidos} já registrado(s) pelo atleta ficaram.";
        return Redirect($"/planos/{Id}");
    }

    // ---------- htmx: células da grade ----------

    public async Task<IActionResult> OnGetCelulaAsync(int semana, DayOfWeek dia, CancellationToken ct)
    {
        if (!await CarregarAsync(ct, aplicacoes: false)) return NotFound();
        return Partial("_PlanCell", Celula(semana, dia));
    }

    public async Task<IActionResult> OnGetNovoItemAsync(int semana, DayOfWeek dia, CancellationToken ct)
    {
        if (!await CarregarAsync(ct, aplicacoes: false)) return NotFound();
        return Partial("_PlanItemForm", await FormAsync(semana, dia, new ItemAvulsoForm(), [], "modelo", ct));
    }

    public async Task<IActionResult> OnPostAdicionarItemAsync(int semana, DayOfWeek dia, string? origem, Guid? templateId,
        [Bind(Prefix = "Avulso")] ItemAvulsoForm avulso, CancellationToken ct)
    {
        Resultado<TrainingPlanItem> r = origem == "avulso"
            ? await planos.AdicionarAvulsoAsync(currentUser.Id, Id, semana, dia, avulso, currentUser.Unidade, ct)
            : templateId is Guid t
                ? await planos.AdicionarDoModeloAsync(currentUser.Id, Id, semana, dia, t, ct)
                : Resultado<TrainingPlanItem>.Invalido("Escolha um treino do catálogo.");
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        if (!await CarregarAsync(ct, aplicacoes: false)) return NotFound();
        if (!r.Ok) return Partial("_PlanItemForm", await FormAsync(semana, dia, avulso, r.Erros, origem ?? "modelo", ct));
        return Partial("_PlanCell", Celula(semana, dia));
    }

    public async Task<IActionResult> OnPostRemoverItemAsync(Guid itemId, int semana, DayOfWeek dia, CancellationToken ct)
    {
        var r = await planos.RemoverItemAsync(currentUser.Id, itemId, ct);
        if (!r.Ok || r.Valor!.PlanId != Id) return NotFound();
        if (!await CarregarAsync(ct, aplicacoes: false)) return NotFound();
        return Partial("_PlanCell", Celula(r.Valor.Semana, r.Valor.DiaSemana));
    }

    private async Task<PlanItemFormVm> FormAsync(int semana, DayOfWeek dia, ItemAvulsoForm avulso, IReadOnlyList<string> erros, string origem, CancellationToken ct)
    {
        var modelos = await catalog.ListarAsync(currentUser.Id, new FiltroCatalogo(), ct);
        return new PlanItemFormVm(Celula(semana, dia), modelos, avulso, erros, modelos.Count == 0 ? "avulso" : origem);
    }

    private async Task<bool> CarregarAsync(CancellationToken ct, bool aplicacoes = true)
    {
        var p = await planos.ObterAsync(currentUser.Id, Id, ct);
        if (p is null) return false;
        Plano = p;
        if (aplicacoes) Aplicacoes = await planos.AplicacoesAsync(currentUser.Id, Id, ct);
        return true;
    }
}
