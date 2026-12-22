using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Pages.Zones;

/// <summary>Base das telas de zonas de um atleta (/zonas e /atletas/{id}/zonas), uma aba por modalidade com zonas.</summary>
public abstract class ZonasPageBase(IAthleteZonesService zonas, ICurrentUser currentUser, AppDbContext db, IModalidades modalidades) : PageModel
{
    protected IAthleteZonesService Zonas => zonas;
    protected ICurrentUser Usuario => currentUser;

    [BindProperty] public ZonasForm Form { get; set; } = new();
    /// <summary>Aba da URL (?modalidade=ciclismo); vazio = Corrida. Vale também no POST.</summary>
    [FromQuery(Name = "modalidade")] public string? ModalidadeUrl { get; set; }
    [TempData] public string? StatusMessage { get; set; }

    public Modalidade Modalidade { get; private set; } = Modalidade.Corrida;
    public IReadOnlyList<Modalidade> Abas => ZonasModalidade.Disponiveis(modalidades);
    public string NomeAtleta { get; protected set; } = "";
    public TabelaZonasView Tabela { get; protected set; } = null!;
    public ModeloZonas? ModeloBase { get; protected set; }
    public bool Editando { get; protected set; }

    /// <summary>Modelo usado quando o atleta não tem sobrescrita (do treinador ou o padrão).</summary>
    protected abstract Task<ModeloZonas?> ModeloBaseAsync(Guid athleteId);

    /// <summary>Resolve a aba pedida; false (modalidade desconhecida, sem zonas ou desligada) → 404.</summary>
    protected bool DefinirModalidade()
    {
        if (ZonasModalidade.DaUrl(ModalidadeUrl, modalidades) is not Modalidade m) return false;
        Modalidade = m;
        return true;
    }

    protected async Task CarregarAsync(Guid athleteId, bool preencherForm)
    {
        NomeAtleta = await db.Users.Where(u => u.Id == athleteId).Select(u => u.Nome).FirstOrDefaultAsync() ?? "";
        ModeloBase = await ModeloBaseAsync(athleteId);
        var atuais = await zonas.ObterAsync(athleteId, Modalidade);
        string? quem = null;
        if (atuais?.AtualizadoPorId is Guid porId)
            quem = porId == currentUser.Id ? "você" : await db.Users.Where(u => u.Id == porId).Select(u => u.Nome).FirstOrDefaultAsync();
        Tabela = TabelaZonasView.Montar(atuais, ModeloBase, currentUser.Unidade, quem, Modalidade);
        if (preencherForm) Form = ZonasForm.De(atuais, ModeloBase, currentUser.Unidade, Modalidade);
        Form.Modalidade = Modalidade;
    }

    protected async Task<IActionResult> SalvarAsync(Guid athleteId)
    {
        var erros = new List<string>();
        var input = Form.ParaInput(currentUser.Unidade, erros);
        // Número ilegível vira null no binding: sem isto, salvar apagaria a referência em silêncio.
        if (new[] { nameof(ZonasForm.FtpWatts), nameof(ZonasForm.FcLimiar), nameof(ZonasForm.FcMax), nameof(ZonasForm.FcRepouso) }
            .Any(c => ModelState.GetFieldValidationState($"{nameof(Form)}.{c}") == ModelValidationState.Invalid))
            erros.Add("Use só números inteiros no FTP e nas frequências cardíacas.");
        if (erros.Count == 0)
        {
            var r = await zonas.SalvarAsync(athleteId, currentUser.Id, input, Modalidade);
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
        if (Modalidade == Modalidade.Ciclismo)
        {
            StatusMessage = "Zonas de ciclismo atualizadas! Os treinos já mostram os novos watts e bpm.";
            return RedirectToPage(new { modalidade = "ciclismo" });
        }
        StatusMessage = "Zonas atualizadas! Os treinos já mostram os novos paces.";
        return RedirectToPage();
    }
}
