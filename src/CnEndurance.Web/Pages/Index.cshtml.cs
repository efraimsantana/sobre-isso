using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages;

/// <summary>Landing pública; usuário logado vai direto para "Hoje".</summary>
public class IndexModel(ICurrentUser currentUser) : PageModel
{
    public IActionResult OnGet() => currentUser.IsAuthenticated ? Redirect(AppRoutes.Hoje) : Page();
}
