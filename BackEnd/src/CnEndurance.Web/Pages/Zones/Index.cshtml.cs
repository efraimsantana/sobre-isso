using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CnEndurance.Web.Pages.Zones;

/// <summary>/zonas — "Minhas zonas" do atleta logado.</summary>
[Authorize(Policy = Policies.Athlete)]
public class IndexModel(IAthleteZonesService zonas, ICurrentUser currentUser, AppDbContext db, IModalidades modalidades)
    : ZonasPageBase(zonas, currentUser, db, modalidades)
{
    protected override Task<ModeloZonas?> ModeloBaseAsync(Guid athleteId) => Zonas.ModeloParaAtletaAsync(athleteId);

    public async Task<IActionResult> OnGetAsync(bool editar = false)
    {
        if (!DefinirModalidade()) return NotFound();
        Editando = editar;
        await CarregarAsync(Usuario.Id, preencherForm: true);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync() => DefinirModalidade() ? await SalvarAsync(Usuario.Id) : NotFound();
}
