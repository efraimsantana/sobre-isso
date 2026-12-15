using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace CnEndurance.Web.Pages.Account;

public class RegisterModel(
    UserManager<ApplicationUser> userManager,
    IEmailSender<ApplicationUser> emailSender,
    AppDbContext db,
    ILogger<RegisterModel> logger) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Informe seu nome.")]
        [StringLength(120)]
        [Display(Name = "Nome")]
        public string Nome { get; set; } = "";

        [Required(ErrorMessage = "Informe seu e-mail.")]
        [EmailAddress(ErrorMessage = "E-mail inválido.")]
        [Display(Name = "E-mail")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Crie uma senha.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "A senha precisa ter pelo menos 8 caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Senha")]
        public string Senha { get; set; } = "";

        [DataType(DataType.Password)]
        [Compare(nameof(Senha), ErrorMessage = "As senhas não conferem.")]
        [Display(Name = "Confirmar senha")]
        public string ConfirmarSenha { get; set; } = "";

        public PapelCadastro Papel { get; set; } = PapelCadastro.Atleta;

        [Display(Name = "Termos")]
        public bool AceitoTermos { get; set; }

        [Display(Name = "Consentimento")]
        public bool ConsentimentoDadosSaude { get; set; }
    }

    public void OnGet(string? returnUrl = null) => ReturnUrl = returnUrl;

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
        var atleta = Input.Papel is PapelCadastro.Atleta or PapelCadastro.Ambos;
        var treinador = Input.Papel is PapelCadastro.Treinador or PapelCadastro.Ambos;

        if (!Input.AceitoTermos)
            ModelState.AddModelError("Input.AceitoTermos", "É preciso aceitar os termos para continuar.");
        if (atleta && !Input.ConsentimentoDadosSaude)
            ModelState.AddModelError("Input.ConsentimentoDadosSaude", "Atletas precisam autorizar o uso dos dados de saúde.");
        if (!ModelState.IsValid) return Page();

        var agora = DateTime.UtcNow;
        var user = new ApplicationUser
        {
            UserName = Input.Email.Trim(),
            Email = Input.Email.Trim(),
            Nome = Input.Nome.Trim(),
            TermosAceitosVersao = AccountConstants.TermosVersaoAtual,
            ConsentimentoDadosSaudeEm = Input.ConsentimentoDadosSaude ? agora : null,
            CriadoEm = agora,
        };

        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            var result = await userManager.CreateAsync(user, Input.Senha);
            if (!result.Succeeded)
            {
                foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, Traduzir(e));
                return Page();
            }

            var roles = new List<string>();
            if (atleta) { roles.Add(Roles.Athlete); db.AthleteProfiles.Add(new AthleteProfile { UserId = user.Id }); }
            if (treinador) { roles.Add(Roles.Coach); db.CoachProfiles.Add(new CoachProfile { UserId = user.Id, CodigoConvite = CodigoConvite.Gerar() }); }
            await userManager.AddToRolesAsync(user, roles);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        logger.LogInformation("Novo cadastro {UserId} ({Papel})", user.Id, Input.Papel);
        await EnviarConfirmacaoAsync(userManager, emailSender, user, Url, Request.Scheme, returnUrl, logger);
        return RedirectToPage("./RegisterConfirmation", new { email = user.Email, returnUrl });
    }

    internal static async Task EnviarConfirmacaoAsync(UserManager<ApplicationUser> userManager, IEmailSender<ApplicationUser> emailSender,
        ApplicationUser user, IUrlHelper url, string scheme, string? returnUrl, ILogger logger)
    {
        try
        {
            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await userManager.GenerateEmailConfirmationTokenAsync(user)));
            var link = url.Page("/Account/ConfirmEmail", null, new { userId = user.Id, code, returnUrl }, scheme)!;
            await emailSender.SendConfirmationLinkAsync(user, user.Email!, HtmlEncoder.Default.Encode(link));
        }
        catch (Exception e)
        {
            logger.LogError(e, "Falha ao enviar e-mail de confirmação para {UserId}", user.Id);
        }
    }

    private static string Traduzir(IdentityError e) => e.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Já existe uma conta com este e-mail.",
        "PasswordTooShort" => "A senha é curta demais.",
        "PasswordRequiresDigit" => "A senha precisa ter pelo menos um número.",
        "PasswordRequiresLower" => "A senha precisa ter pelo menos uma letra minúscula.",
        "InvalidEmail" => "E-mail inválido.",
        _ => e.Description,
    };
}
