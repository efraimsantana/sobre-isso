using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Zones;

/// <summary>/zonas/modelo — modelo de zonas padrão do treinador (CoachProfile.ModeloZonasPadrao).</summary>
[Authorize(Policy = Policies.Coach)]
public class ModelModel(IAthleteZonesService zonas, ICurrentUser currentUser) : PageModel
{
    [BindProperty] public List<DefinicaoZona> Zonas { get; set; } = [];
    [TempData] public string? StatusMessage { get; set; }
    public bool Personalizado { get; private set; }

    public async Task OnGetAsync()
    {
        var modelo = await zonas.ModeloDoTreinadorAsync(currentUser.Id);
        Personalizado = modelo is { Zonas.Count: > 0 };
        Zonas = (Personalizado ? modelo! : ModeloZonas.Padrao()).Zonas;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var erros = await zonas.SalvarModeloAsync(currentUser.Id, new ModeloZonas { Zonas = Zonas });
        if (erros.Count > 0)
        {
            foreach (var e in erros) ModelState.AddModelError(string.Empty, e);
            Personalizado = true;
            return Page();
        }
        StatusMessage = "Modelo de zonas salvo. Vale para os atletas sem limites personalizados.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRestaurarAsync()
    {
        await zonas.SalvarModeloAsync(currentUser.Id, null);
        StatusMessage = "Modelo padrão restaurado.";
        return RedirectToPage();
    }
}
