using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CnEndurance.Web.Pages.Zones;

/// <summary>/zonas — "Minhas zonas" do atleta logado.</summary>
[Authorize(Policy = Policies.Athlete)]
public class IndexModel(IAthleteZonesService zonas, ICurrentUser currentUser, AppDbContext db)
    : ZonasPageBase(zonas, currentUser, db)
{
    protected override Task<ModeloZonas?> ModeloBaseAsync(Guid athleteId) => Zonas.ModeloParaAtletaAsync(athleteId);

    public async Task OnGetAsync(bool editar = false)
    {
        Editando = editar;
        await CarregarAsync(Usuario.Id, preencherForm: true);
    }

    public Task<IActionResult> OnPostAsync() => SalvarAsync(Usuario.Id);
}
