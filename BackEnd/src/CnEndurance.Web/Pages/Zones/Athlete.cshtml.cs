using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CnEndurance.Web.Pages.Zones;

/// <summary>/atletas/{athleteId}/zonas — zonas do atleta vistas/editadas pelo treinador com vínculo ativo.</summary>
[Authorize(Policy = Policies.Coach)]
public class AthleteModel(IAthleteZonesService zonas, ICurrentUser currentUser, AppDbContext db, ICoachingAccess access, IModalidades modalidades)
    : ZonasPageBase(zonas, currentUser, db, modalidades)
{
    [FromRoute] public Guid AthleteId { get; set; }

    protected override Task<ModeloZonas?> ModeloBaseAsync(Guid athleteId) => Zonas.ModeloDoTreinadorAsync(Usuario.Id);

    public async Task<IActionResult> OnGetAsync(bool editar = false)
    {
        if (!await access.IsActiveCoachOfAsync(Usuario.Id, AthleteId) || !DefinirModalidade()) return NotFound();
        Editando = editar;
        await CarregarAsync(AthleteId, preencherForm: true);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await access.IsActiveCoachOfAsync(Usuario.Id, AthleteId) || !DefinirModalidade()) return NotFound();
        return await SalvarAsync(AthleteId);
    }
}
