using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Pages.Zones;

/// <summary>Base das telas de zonas de um atleta (/zonas e /atletas/{id}/zonas).</summary>
public abstract class ZonasPageBase(IAthleteZonesService zonas, ICurrentUser currentUser, AppDbContext db) : PageModel
{
    protected IAthleteZonesService Zonas => zonas;
    protected ICurrentUser Usuario => currentUser;

    [BindProperty] public ZonasForm Form { get; set; } = new();
    [TempData] public string? StatusMessage { get; set; }

    public string NomeAtleta { get; protected set; } = "";
    public TabelaZonasView Tabela { get; protected set; } = null!;
    public ModeloZonas? ModeloBase { get; protected set; }
    public bool Editando { get; protected set; }

    /// <summary>Modelo usado quando o atleta não tem sobrescrita (do treinador ou o padrão).</summary>
    protected abstract Task<ModeloZonas?> ModeloBaseAsync(Guid athleteId);

    protected async Task CarregarAsync(Guid athleteId, bool preencherForm)
    {
        NomeAtleta = await db.Users.Where(u => u.Id == athleteId).Select(u => u.Nome).FirstOrDefaultAsync() ?? "";
        ModeloBase = await ModeloBaseAsync(athleteId);
        var atuais = await zonas.ObterAsync(athleteId);
        string? quem = null;
        if (atuais?.AtualizadoPorId is Guid porId)
            quem = porId == currentUser.Id ? "você" : await db.Users.Where(u => u.Id == porId).Select(u => u.Nome).FirstOrDefaultAsync();
        Tabela = TabelaZonasView.Montar(atuais, ModeloBase, currentUser.Unidade, quem);
        if (preencherForm) Form = ZonasForm.De(atuais, ModeloBase, currentUser.Unidade);
    }

    protected async Task<IActionResult> SalvarAsync(Guid athleteId)
    {
        var erros = new List<string>();
        var input = Form.ParaInput(currentUser.Unidade, erros);
        if (erros.Count == 0)
        {
            var r = await zonas.SalvarAsync(athleteId, currentUser.Id, input);
            if (!r.Permitido) return NotFound();
            erros.AddRange(r.Erros);
        }
        if (erros.Count > 0)
        {
            foreach (var e in erros) ModelState.AddModelError(string.Empty, e);
            Editando = true;
            await CarregarAsync(athleteId, preencherForm: false);
            return Page();
        }
        StatusMessage = "Zonas atualizadas! Os treinos já mostram os novos paces.";
        return RedirectToPage();
    }
}
