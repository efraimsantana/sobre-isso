using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Catalog;

/// <summary>/catalogo — modelos de treino do treinador logado.</summary>
[Authorize(Policy = Policies.Coach)]
public class IndexModel(ICatalogService catalog, ICurrentUser currentUser) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public string? Tag { get; set; }
    [BindProperty(SupportsGet = true)] public Modalidade? Modalidade { get; set; }
    [BindProperty(SupportsGet = true)] public TipoTreino? Tipo { get; set; }
    [BindProperty(SupportsGet = true)] public bool Arquivados { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public IReadOnlyList<WorkoutTemplate> Modelos { get; private set; } = [];
    public IReadOnlyList<string> Tags { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Modelos = await catalog.ListarAsync(currentUser.Id, new FiltroCatalogo(Busca, Tag, Tipo, Arquivados, Modalidade));
        Tags = await catalog.TagsAsync(currentUser.Id);
    }
}
