using System.ComponentModel.DataAnnotations;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Account;

public class LoginModel(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    AdminBootstrapper adminBootstrapper,
    ILogger<LoginModel> logger) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public string? ReturnUrl { get; set; }
    public bool EmailNaoConfirmado { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Informe seu e-mail.")]
        [EmailAddress(ErrorMessage = "E-mail inválido.")]
        [Display(Name = "E-mail")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Informe sua senha.")]
        [DataType(DataType.Password)]
        [Display(Name = "Senha")]
        public string Senha { get; set; } = "";

        [Display(Name = "Manter conectado")]
        public bool Lembrar { get; set; } = true;
    }

    public void OnGet(string? returnUrl = null) => ReturnUrl = returnUrl;

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
        if (!ModelState.IsValid) return Page();

        // Valida a senha sem emitir o cookie: se a conta é de Admin:Emails, o papel entra antes, já nas claims.
        var conta = await userManager.FindByEmailAsync(Input.Email);
        var result = conta is null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await signInManager.CheckPasswordSignInAsync(conta, Input.Senha, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            await adminBootstrapper.GarantirAsync(conta!);
            await signInManager.SignInAsync(conta!, Input.Lembrar);
            logger.LogInformation("Login de {Email}", Input.Email);
            return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : AppRoutes.Hoje);
        }
        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Muitas tentativas. Tente de novo em alguns minutos.");
            return Page();
        }
        if (result.IsNotAllowed && await userManager.FindByEmailAsync(Input.Email) is { EmailConfirmed: false } user
            && await userManager.CheckPasswordAsync(user, Input.Senha))
        {
            EmailNaoConfirmado = true;
            return Page();
        }

        ModelState.AddModelError(string.Empty, "E-mail ou senha incorretos.");
        return Page();
    }
}
