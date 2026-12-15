using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Account;

/// <summary>Troca "Modo Atleta" / "Modo Treinador" (cookie cn_modo) para quem tem os dois papéis.</summary>
public class ModeModel(ICurrentUser currentUser) : PageModel
{
    public IActionResult OnGet() => Redirect(AppRoutes.Hoje);

    public IActionResult OnPost(ModoUso modo, string? returnUrl = null)
    {
        if (currentUser.IsAthlete && currentUser.IsCoach)
        {
            Response.Cookies.Append(CurrentUser.ModoCookie, modo.ToString(), new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                MaxAge = TimeSpan.FromDays(365),
            });
        }
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : AppRoutes.Hoje);
    }
}
