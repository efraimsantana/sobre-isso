using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace CnEndurance.Web.Pages.Account;

public class ForgotPasswordModel(
    UserManager<ApplicationUser> userManager,
    IEmailSender<ApplicationUser> emailSender,
    ILogger<ForgotPasswordModel> logger) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Informe seu e-mail."), EmailAddress(ErrorMessage = "E-mail inválido.")]
    public string Email { get; set; } = "";

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = await userManager.FindByEmailAsync(Email);
        if (user is { EmailConfirmed: true })
        {
            try
            {
                var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await userManager.GeneratePasswordResetTokenAsync(user)));
                var link = Url.Page("/Account/ResetPassword", null, new { code, email = user.Email }, Request.Scheme)!;
                await emailSender.SendPasswordResetLinkAsync(user, user.Email!, HtmlEncoder.Default.Encode(link));
            }
            catch (Exception e)
            {
                logger.LogError(e, "Falha ao enviar e-mail de redefinição para {UserId}", user.Id);
            }
        }
        // Resposta neutra: não revela se o e-mail existe.
        return RedirectToPage("./ForgotPasswordConfirmation");
    }
}
