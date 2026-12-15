using System.ComponentModel.DataAnnotations;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Privacy;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Privacy;

/// <summary>/privacidade — consentimentos, exportar meus dados, excluir conta (LGPD).</summary>
public class IndexModel(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IPrivacyService privacy,
    ICurrentUser currentUser,
    ILogger<IndexModel> logger) : PageModel
{
    public ApplicationUser Usuario { get; private set; } = null!;
    public bool TermosAtualizados => Usuario.TermosAceitosVersao == AccountConstants.TermosVersaoAtual;
    public string TermosVersaoAtual => AccountConstants.TermosVersaoAtual;

    [TempData] public string? StatusMessage { get; set; }

    [BindProperty] public ExclusaoInput Exclusao { get; set; } = new();

    public sealed class ExclusaoInput
    {
        [Required(ErrorMessage = "Digite sua senha para confirmar.")]
        [DataType(DataType.Password)]
        public string Senha { get; set; } = "";

        public bool Entendi { get; set; }
    }

    private async Task<bool> CarregarAsync()
    {
        var u = await users.GetUserAsync(User);
        if (u is null) return false;
        Usuario = u;
        return true;
    }

    public async Task<IActionResult> OnGetAsync() => await CarregarAsync() ? Page() : NotFound();

    /// <summary>Download do ZIP (dados.json + fotos/).</summary>
    public async Task<IActionResult> OnGetExportarAsync(CancellationToken ct)
    {
        var userId = currentUser.Id;
        var ms = new MemoryStream();
        await privacy.ExportAsync(userId, ms, ct);
        ms.Position = 0;
        logger.LogInformation("Exportação de dados gerada para {UserId}", userId);
        return File(ms, "application/zip", $"cn-endurance-meus-dados-{DateTime.UtcNow:yyyyMMdd}.zip");
    }

    public async Task<IActionResult> OnPostAceitarTermosAsync()
    {
        if (!await CarregarAsync()) return NotFound();
        Usuario.TermosAceitosVersao = AccountConstants.TermosVersaoAtual;
        await users.UpdateAsync(Usuario);
        StatusMessage = "Termos aceitos. Obrigado!";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostConsentimentoSaudeAsync(bool autorizar)
    {
        if (!await CarregarAsync()) return NotFound();
        Usuario.ConsentimentoDadosSaudeEm = autorizar ? DateTime.UtcNow : null;
        await users.UpdateAsync(Usuario);
        StatusMessage = autorizar
            ? "Consentimento registrado."
            : "Consentimento retirado. Seus treinadores não devem mais registrar dados de saúde; para apagar o que já existe, exclua a conta.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostExcluirAsync(CancellationToken ct)
    {
        if (!await CarregarAsync()) return NotFound();
        if (!Exclusao.Entendi)
            ModelState.AddModelError("Exclusao.Entendi", "Marque que você entendeu que a exclusão é definitiva.");
        if (!ModelState.IsValid) return Page();

        if (!await users.CheckPasswordAsync(Usuario, Exclusao.Senha))
        {
            ModelState.AddModelError("Exclusao.Senha", "Senha incorreta.");
            return Page();
        }

        await privacy.DeleteAccountAsync(Usuario.Id, ct);
        await signIn.SignOutAsync();
        return RedirectToPage("/Privacy/Deleted");
    }
}
