using System.ComponentModel.DataAnnotations;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Pages.Account;

/// <summary>/perfil — dados pessoais, foto, preferências, dados de atleta/treinador e ativação do segundo papel.</summary>
[EnableRateLimiting(RateLimitPolicies.Upload)] // POSTs (inclui upload da foto); GET não é limitado
[RequestSizeLimit(UploadLimiteBytes)]
[RequestFormLimits(MultipartBodyLengthLimit = UploadLimiteBytes)]
public class ProfileModel(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    FotoPerfilService fotos,
    PerfilService perfis,
    ICurrentUser currentUser) : PageModel
{
    /// <summary>Foto de perfil (5 MB) + folga para o restante do formulário.</summary>
    public const long UploadLimiteBytes = FotoPerfilService.TamanhoMaximo + 1024 * 1024;

    [TempData] public string? StatusMessage { get; set; }

    public DadosInput Dados { get; set; } = new();
    public AtletaInput Atleta { get; set; } = new();
    public TreinadorInput Treinador { get; set; } = new();

    public string NomeAtual { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string? FotoUrl { get; private set; }
    public bool EhAtleta { get; private set; }
    public bool EhTreinador { get; private set; }
    public bool TemConsentimento { get; private set; }
    public string? CodigoConvite { get; private set; }

    public class DadosInput
    {
        [Required(ErrorMessage = "Informe seu nome.")]
        [StringLength(120, ErrorMessage = "Nome muito longo.")]
        [Display(Name = "Nome")]
        public string Nome { get; set; } = "";

        [StringLength(30)]
        [Display(Name = "Telefone / WhatsApp")]
        public string? Telefone { get; set; }

        [Display(Name = "Data de nascimento")]
        public DateOnly? DataNascimento { get; set; }

        public UnidadeDistancia Unidade { get; set; } = UnidadeDistancia.Km;
        public Tema Tema { get; set; } = Tema.Escuro;
    }

    public class AtletaInput
    {
        [StringLength(500)]
        [Display(Name = "Objetivo")]
        public string? Objetivo { get; set; }

        [Display(Name = "Nível de experiência")]
        public NivelExperiencia? NivelExperiencia { get; set; }

        [Display(Name = "Sexo")]
        public Sexo? Sexo { get; set; }

        [Range(20, 300, ErrorMessage = "Peso entre 20 e 300 kg.")]
        [Display(Name = "Peso (kg)")]
        public decimal? PesoKg { get; set; }

        [StringLength(2000)]
        [Display(Name = "Observações de saúde")]
        public string? ObservacoesSaude { get; set; }
    }

    public class TreinadorInput
    {
        [StringLength(2000)]
        [Display(Name = "Bio")]
        public string? Bio { get; set; }

        [StringLength(30)]
        [Display(Name = "CREF (opcional)")]
        public string? Cref { get; set; }

        [StringLength(500)]
        [Display(Name = "Especialidades")]
        public string? Especialidades { get; set; }

        [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Cor inválida.")]
        [Display(Name = "Cor no calendário")]
        public string CorNoCalendario { get; set; } = "#FD5602";

        [Display(Name = "Aceitando novos alunos")]
        public bool AceitandoAlunos { get; set; } = true;
    }

    public async Task OnGetAsync() => await CarregarAsync(preencherInputs: true);

    public async Task<IActionResult> OnPostDadosAsync([Bind(Prefix = nameof(Dados))] DadosInput input)
    {
        Dados = input;
        if (!Enum.IsDefined(input.Unidade)) ModelState.AddModelError("Dados.Unidade", "Unidade inválida.");
        if (!Enum.IsDefined(input.Tema)) ModelState.AddModelError("Dados.Tema", "Tema inválido.");
        if (input.DataNascimento is { } dn && (dn > DateOnly.FromDateTime(DateTime.Today) || dn.Year < 1900))
            ModelState.AddModelError("Dados.DataNascimento", "Data de nascimento inválida.");
        if (!ModelState.IsValid) { await CarregarAsync(preencherInputs: false); return Page(); }

        var user = await UsuarioAsync();
        user.Nome = input.Nome.Trim();
        user.Telefone = string.IsNullOrWhiteSpace(input.Telefone) ? null : input.Telefone.Trim();
        user.DataNascimento = input.DataNascimento;
        user.UnidadeDistancia = input.Unidade;
        user.Tema = input.Tema;
        await db.SaveChangesAsync();
        await signInManager.RefreshSignInAsync(user); // nome, unidade e tema vêm das claims
        StatusMessage = "Perfil atualizado!";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostFotoAsync(IFormFile? foto)
    {
        var r = await fotos.EnviarAsync(currentUser.Id, foto);
        StatusMessage = r switch
        {
            FotoPerfilService.Resultado.Ok => "Foto atualizada!",
            FotoPerfilService.Resultado.Vazia => "Erro: escolha uma imagem.",
            FotoPerfilService.Resultado.GrandeDemais => "Erro: a foto pode ter no máximo 5 MB.",
            _ => "Erro: use uma imagem JPG, PNG ou WebP.",
        };
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRemoverFotoAsync()
    {
        await fotos.RemoverAsync(currentUser.Id);
        StatusMessage = "Foto removida.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAtletaAsync([Bind(Prefix = nameof(Atleta))] AtletaInput input)
    {
        if (!currentUser.IsAthlete) return NotFound();
        Atleta = input;
        if (!ModelState.IsValid) { await CarregarAsync(preencherInputs: false); return Page(); }

        var perfil = await db.AthleteProfiles.SingleOrDefaultAsync(p => p.UserId == currentUser.Id);
        if (perfil is null) db.AthleteProfiles.Add(perfil = new AthleteProfile { UserId = currentUser.Id });
        perfil.Objetivo = Limpar(input.Objetivo);
        perfil.NivelExperiencia = input.NivelExperiencia is { } n && Enum.IsDefined(n) ? n : null;
        perfil.Sexo = input.Sexo is { } s && Enum.IsDefined(s) ? s : null;
        perfil.PesoKg = input.PesoKg;
        perfil.ObservacoesSaude = Limpar(input.ObservacoesSaude);
        await db.SaveChangesAsync();
        StatusMessage = "Dados de atleta salvos!";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostTreinadorAsync([Bind(Prefix = nameof(Treinador))] TreinadorInput input)
    {
        if (!currentUser.IsCoach) return NotFound();
        Treinador = input;
        if (!ModelState.IsValid) { await CarregarAsync(preencherInputs: false); return Page(); }

        var perfil = await db.CoachProfiles.SingleOrDefaultAsync(p => p.UserId == currentUser.Id);
        if (perfil is null) return NotFound();
        perfil.Bio = Limpar(input.Bio);
        perfil.Cref = Limpar(input.Cref);
        perfil.Especialidades = Limpar(input.Especialidades);
        perfil.CorNoCalendario = GrupoService.CorValida(input.CorNoCalendario) ?? perfil.CorNoCalendario;
        perfil.AceitandoAlunos = input.AceitandoAlunos;
        await db.SaveChangesAsync();
        StatusMessage = "Dados de treinador salvos!";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAtivarAtletaAsync(bool consentimentoDadosSaude)
    {
        var user = await UsuarioAsync();
        if (!await perfis.AtivarAtletaAsync(user, consentimentoDadosSaude))
        {
            StatusMessage = "Erro: para ativar o perfil de atleta, autorize o uso dos dados de saúde.";
            return RedirectToPage();
        }
        await signInManager.RefreshSignInAsync(user); // papéis novos no cookie
        StatusMessage = "Perfil de atleta ativado! Agora você pode buscar um treinador.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAtivarTreinadorAsync()
    {
        var user = await UsuarioAsync();
        await perfis.AtivarTreinadorAsync(user);
        await signInManager.RefreshSignInAsync(user);
        StatusMessage = "Perfil de treinador ativado! Complete seus dados e compartilhe seu convite.";
        return RedirectToPage();
    }

    private async Task<ApplicationUser> UsuarioAsync() =>
        await userManager.GetUserAsync(User) ?? throw new InvalidOperationException("Usuário não encontrado.");

    private static string? Limpar(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async Task CarregarAsync(bool preencherInputs)
    {
        var user = await db.Users.AsNoTracking()
            .Include(u => u.AthleteProfile).Include(u => u.CoachProfile)
            .SingleAsync(u => u.Id == currentUser.Id);
        NomeAtual = user.Nome;
        Email = user.Email ?? "";
        FotoUrl = await fotos.UrlAsync(user.FotoPerfilKey);
        EhAtleta = currentUser.IsAthlete;
        EhTreinador = currentUser.IsCoach;
        TemConsentimento = user.ConsentimentoDadosSaudeEm is not null;
        CodigoConvite = user.CoachProfile?.CodigoConvite;
        if (!preencherInputs) return;

        Dados = new DadosInput
        {
            Nome = user.Nome, Telefone = user.Telefone, DataNascimento = user.DataNascimento,
            Unidade = user.UnidadeDistancia, Tema = user.Tema,
        };
        if (user.AthleteProfile is { } a)
            Atleta = new AtletaInput
            {
                Objetivo = a.Objetivo, NivelExperiencia = a.NivelExperiencia, Sexo = a.Sexo,
                PesoKg = a.PesoKg, ObservacoesSaude = a.ObservacoesSaude,
            };
        if (user.CoachProfile is { } c)
            Treinador = new TreinadorInput
            {
                Bio = c.Bio, Cref = c.Cref, Especialidades = c.Especialidades,
                CorNoCalendario = c.CorNoCalendario, AceitandoAlunos = c.AceitandoAlunos,
            };
    }

    public static string Rotulo(NivelExperiencia n) => n switch
    {
        NivelExperiencia.Iniciante => "Iniciante",
        NivelExperiencia.Intermediario => "Intermediário",
        NivelExperiencia.Avancado => "Avançado",
        NivelExperiencia.Elite => "Elite",
        _ => n.ToString(),
    };

    public static string Rotulo(Sexo s) => s switch
    {
        Sexo.Feminino => "Feminino",
        Sexo.Masculino => "Masculino",
        Sexo.Outro => "Outro",
        Sexo.PrefiroNaoInformar => "Prefiro não informar",
        _ => s.ToString(),
    };
}
