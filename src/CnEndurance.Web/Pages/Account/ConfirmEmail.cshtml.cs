using System.Text;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace CnEndurance.Web.Pages.Account;

public class ConfirmEmailModel(UserManager<ApplicationUser> userManager) : PageModel
{
    public bool Sucesso { get; private set; }
    public string? ReturnUrl { get; private set; }

    public async Task OnGetAsync(Guid? userId, string? code, string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
        if (userId is null || string.IsNullOrEmpty(code)) return;
        var user = await userManager.FindByIdAsync(userId.Value.ToString());
        if (user is null) return;
        try
        {
            var token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
            Sucesso = (await userManager.ConfirmEmailAsync(user, token)).Succeeded;
        }
        catch (FormatException)
        {
            Sucesso = false;
        }
    }
}
