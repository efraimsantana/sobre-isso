using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Catalog;

/// <summary>/catalogo/treino/{id?} — criar ou editar um modelo do catálogo (só o treinador dono; outro → 404).</summary>
[Authorize(Policy = Policies.Coach)]
public class EditModel(ICatalogService catalog, IAthleteZonesService zonas, ICurrentUser currentUser) : PageModel
{
    public const string Prefixo = "Input.Passos";

    [FromRoute] public Guid? Id { get; set; }
    [BindProperty] public TemplateForm Input { get; set; } = new();
    [TempData] public string? StatusMessage { get; set; }

    public WorkoutTemplate? Template { get; private set; }
    public EditorPassosView Editor { get; private set; } = null!;
    public IReadOnlyList<string> TagsExistentes { get; private set; } = [];
    private ModeloZonas? _modelo;

    public async Task<IActionResult> OnGetAsync()
    {
        if (Id is Guid id)
        {
            Template = await catalog.ObterAsync(currentUser.Id, id);
            if (Template is null) return NotFound();
            Input.PreencherDe(Template.Nome, Template.Tipo, Template.Descricao, Template.Estrutura, currentUser.Unidade, Template.Modalidade);
            Input.Tags = string.Join(", ", Template.Tags);
        }
        else
        {
            Input.Passos = TreinoForm.PassosIniciais(Input.Modalidade);
        }
        await MontarAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Id is Guid id0)
        {
            Template = await catalog.ObterAsync(currentUser.Id, id0);
            if (Template is null) return NotFound();
        }
        var erros = new List<string>();
        var estrutura = Input.Estrutura(currentUser.Unidade, erros);
        if (erros.Count == 0)
        {
            var input = new TemplateInput(Input.Nome ?? "", Input.Tipo, Input.Descricao, estrutura, CatalogService.LerTags(Input.Tags), Input.Modalidade);
            var r = Id is Guid id
                ? await catalog.AtualizarAsync(currentUser.Id, id, input)
                : await catalog.CriarAsync(currentUser.Id, input);
            if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
            if (r.Ok)
            {
                StatusMessage = Id is null ? "Treino criado no catálogo." : "Treino atualizado. Treinos já enviados não mudam.";
                return RedirectToPage("/Catalog/Index");
            }
            erros.AddRange(r.Erros);
        }
        foreach (var e in erros) ModelState.AddModelError(string.Empty, e);
        await MontarAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostPassosAsync(string? acao, string? caminho, TipoPasso? tipo)
    {
        if (Id is Guid id && await catalog.ObterAsync(currentUser.Id, id) is null) return NotFound();
        _modelo = await zonas.ModeloDoTreinadorAsync(currentUser.Id);
        var view = EditorPassos.Processar(Input, Prefixo, currentUser.Unidade, UrlPassos(), acao, caminho, tipo, Previa);
        return Partial("_EditorPassos", view);
    }

    public async Task<IActionResult> OnPostArquivarAsync(bool arquivar)
    {
        if (Id is not Guid id) return NotFound();
        var r = await catalog.ArquivarAsync(currentUser.Id, id, arquivar);
        if (!r.Ok) return NotFound();
        StatusMessage = arquivar ? $"\"{r.Valor!.Nome}\" arquivado." : $"\"{r.Valor!.Nome}\" de volta ao catálogo.";
        return RedirectToPage("/Catalog/Index");
    }

    public async Task<IActionResult> OnPostDuplicarAsync()
    {
        if (Id is not Guid id) return NotFound();
        var r = await catalog.DuplicarAsync(currentUser.Id, id);
        if (!r.Ok) return NotFound();
        StatusMessage = "Cópia criada. Ajuste o que quiser.";
        return RedirectToPage("/Catalog/Edit", new { id = r.Valor!.Id });
    }

    private async Task MontarAsync()
    {
        _modelo = await zonas.ModeloDoTreinadorAsync(currentUser.Id);
        TagsExistentes = await catalog.TagsAsync(currentUser.Id);
        Editor = EditorPassos.Montar(Input, Prefixo, currentUser.Unidade, UrlPassos(), Previa);
    }

    private EstruturaView Previa(EstruturaTreino e) =>
        WorkoutStructureRenderer.Montar(e, null, _modelo, currentUser.Unidade, paraAtleta: false, modalidade: Input.Modalidade);

    private string UrlPassos() => $"{Request.PathBase}{Request.Path}?handler=Passos";
}
