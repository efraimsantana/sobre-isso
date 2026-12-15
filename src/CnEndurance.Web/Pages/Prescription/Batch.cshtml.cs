using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Prescription;

/// <summary>/enviar/lote/{id} — detalhes de um envio em massa e "desfazer".</summary>
[Authorize(Policy = Policies.Coach)]
public class BatchModel(IPrescriptionService prescricao, ICurrentUser currentUser) : PageModel
{
    [FromRoute] public Guid Id { get; set; }
    [TempData] public string? StatusMessage { get; set; }
    public LoteDetalhe Lote { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync()
    {
        var lote = await prescricao.ObterLoteAsync(currentUser.Id, Id);
        if (lote is null) return NotFound();
        Lote = lote;
        return Page();
    }

    public async Task<IActionResult> OnPostDesfazerAsync()
    {
        var r = await prescricao.DesfazerLoteAsync(currentUser.Id, Id);
        if (!r.Ok) return NotFound();
        var (removidos, mantidos) = (r.Valor!.Removidos, r.Valor.Mantidos);
        StatusMessage = mantidos == 0
            ? $"Envio desfeito: {removidos} treino(s) removido(s)."
            : $"{removidos} treino(s) removido(s). {mantidos} ficaram porque o atleta já registrou.";
        return mantidos == 0 ? RedirectToPage("/Prescription/Send") : RedirectToPage();
    }
}
