using System.ComponentModel.DataAnnotations;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Account;

public class ResendEmailConfirmationModel(
    UserManager<ApplicationUser> userManager,
    IEmailSender<ApplicationUser> emailSender,
    ILogger<ResendEmailConfirmationModel> logger) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Informe seu e-mail."), EmailAddress(ErrorMessage = "E-mail inválido.")]
    public string Email { get; set; } = "";

    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = await userManager.FindByEmailAsync(Email);
        if (user is not null && !user.EmailConfirmed)
            await RegisterModel.EnviarConfirmacaoAsync(userManager, emailSender, user, Url, Request.Scheme, null, logger);
        // Mensagem neutra: não revela se o e-mail existe.
        StatusMessage = "Se houver uma conta pendente com este e-mail, enviamos um novo link.";
        return Page();
    }
}
