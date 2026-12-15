using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Calendar;

/// <summary>/atletas/{id}/calendario → /calendario?atleta={id} (vínculo ativo, senão 404).</summary>
public class AthleteModel(ICoachingAccess access, ICurrentUser currentUser) : PageModel
{
    public async Task<IActionResult> OnGetAsync(Guid athleteId, string? data, CancellationToken ct)
    {
        if (!await access.IsActiveCoachOfAsync(currentUser.Id, athleteId, ct)) return NotFound();
        var q = $"/calendario?atleta={athleteId}";
        if (Datas.TryLer(data, out var d)) q += "&data=" + Datas.Iso(d);
        return Redirect(q);
    }
}
