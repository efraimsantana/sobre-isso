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

/// <summary>
/// /perfil — dados pessoais, foto, preferências, dados de atleta/treinador, ativação do perfil de atleta e
/// solicitação do perfil de treinador (docs/PLANO-APROVACAO-TREINADOR.md §6.2).
/// </summary>
[EnableRateLimiting(RateLimitPolicies.Upload)] // POSTs (inclui upload da foto); GET não é limitado
[RequestSizeLimit(UploadLimiteBytes)]
[RequestFormLimits(MultipartBodyLengthLimit = UploadLimiteBytes)]
public class ProfileModel(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    FotoPerfilService fotos,
    PerfilService perfis,
    SolicitacaoTreinadorService solicitacoes,
    IModalidades modalidades,
    ICurrentUser currentUser) : PageModel
{
    /// <summary>Foto de perfil (5 MB) + folga para o restante do formulário.</summary>
    public const long UploadLimiteBytes = FotoPerfilService.TamanhoMaximo + 1024 * 1024;

    [TempData] public string? StatusMessage { get; set; }

    public DadosInput Dados { get; set; } = new();
    public AtletaInput Atleta { get; set; } = new();
    public TreinadorInput Treinador { get; set; } = new();
    public SolicitacaoInput Solicitacao { get; set; } = new();

    public string NomeAtual { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string? FotoUrl { get; private set; }
    public bool EhAtleta { get; private set; }
    public bool EhTreinador { get; private set; }
    public bool TemConsentimento { get; private set; }
    public string? CodigoConvite { get; private set; }
    public bool EhAdmin { get; private set; }
    public int PendentesAdmin { get; private set; }
    public bool EmailConfirmado { get; private set; }
    /// <summary>Última solicitação de treinador do usuário (card "Quero ser treinador").</summary>
    public SolicitacaoTreinador? MinhaSolicitacao { get; private set; }
    /// <summary>Erro de regra devolvido pelo serviço ao enviar a solicitação.</summary>
    public string? SolicitacaoErro { get; private set; }
    public IReadOnlyList<Modalidade> ModalidadesHabilitadas => modalidades.Habilitadas;
    public bool SolicitacaoPendente => MinhaSolicitacao?.Status == StatusSolicitacaoTreinador.Pendente;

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

    /// <summary>Mesmos limites da entidade <see cref="SolicitacaoTreinador"/>.</summary>
    public class SolicitacaoInput
    {
        [StringLength(2000, ErrorMessage = "Bio muito longa (máximo 2000 caracteres).")]
        [Display(Name = "Bio")]
        public string? Bio { get; set; }

        [StringLength(30, ErrorMessage = "CREF muito longo (máximo 30 caracteres).")]
        [Display(Name = "CREF (opcional)")]
        public string? Cref { get; set; }

        [Display(Name = "Modalidades")]
        public List<Modalidade> Modalidades { get; set; } = [];

        [StringLength(500, ErrorMessage = "Especialidades muito longas (máximo 500 caracteres).")]
        [Display(Name = "Especialidades")]
        public string? Especialidades { get; set; }

        [StringLength(1000, ErrorMessage = "Mensagem muito longa (máximo 1000 caracteres).")]
        [Display(Name = "Conte sua experiência")]
        public string? Mensagem { get; set; }
    }

    public async Task OnGetAsync() => await CarregarAsync(preencherInputs: true);

    /// <summary>
    /// Destino da notificação de aprovação: atualiza os papéis no cookie (§5 "Atualizar as claims") e, se o
    /// usuário agora é treinador, já entra no modo Treinador.
    /// </summary>
    public async Task<IActionResult> OnGetAtualizarPapeisAsync()
    {
        var user = await UsuarioAsync();
        await signInManager.RefreshSignInAsync(user);
        if (await userManager.IsInRoleAsync(user, Roles.Coach))
        {
            Response.Cookies.Append(CurrentUser.ModoCookie, nameof(ModoUso.Treinador), new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                MaxAge = TimeSpan.FromDays(365),
            });
            StatusMessage = "Seu perfil de treinador foi aprovado!";
        }
        return RedirectToPage();
    }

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

    public async Task<IActionResult> OnPostSolicitarTreinadorAsync([Bind(Prefix = nameof(Solicitacao))] SolicitacaoInput input)
    {
        if (currentUser.IsCoach) return NotFound();
        Solicitacao = input;
        if (ModelState.IsValid)
        {
            var r = await solicitacoes.SolicitarAsync(currentUser.Id,
                new DadosSolicitacao(input.Bio, input.Cref, input.Modalidades ?? [], input.Especialidades, input.Mensagem));
            if (r.Ok)
            {
                StatusMessage = r.Mensagem;
                return RedirectToPage(null, null, null, "treinador");
            }
            SolicitacaoErro = r.Mensagem;
        }
        await CarregarAsync(preencherInputs: false);
        return Page();
    }

    public async Task<IActionResult> OnPostCancelarSolicitacaoAsync()
    {
        StatusMessage = await solicitacoes.CancelarAsync(currentUser.Id)
            ? "Solicitação cancelada."
            : "Erro: não há solicitação em análise.";
        return RedirectToPage(null, null, null, "treinador");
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
        EmailConfirmado = user.EmailConfirmed;
        EhAdmin = currentUser.IsAdmin;
        if (EhAdmin) PendentesAdmin = (await solicitacoes.PendentesAsync()).Count;
        if (!EhTreinador) MinhaSolicitacao = await solicitacoes.MinhaAsync(user.Id);
        if (!preencherInputs) return;

        // Recusada: o formulário volta com os dados do pedido anterior para facilitar o reenvio.
        Solicitacao = MinhaSolicitacao is { Status: StatusSolicitacaoTreinador.Recusada } anterior
            ? new SolicitacaoInput
            {
                Bio = anterior.Bio, Cref = anterior.Cref, Modalidades = [.. anterior.Modalidades],
                Especialidades = anterior.Especialidades, Mensagem = anterior.Mensagem,
            }
            : new SolicitacaoInput { Modalidades = modalidades.Habilitadas.Count == 1 ? [.. modalidades.Habilitadas] : [] };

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

    public static string Rotulo(Modalidade m) => m switch
    {
        Modalidade.Corrida => "Corrida",
        Modalidade.Natacao => "Natação",
        Modalidade.Ciclismo => "Ciclismo",
        _ => m.ToString(),
    };

    private static readonly TimeZoneInfo Fuso = AcharFuso();

    private static TimeZoneInfo AcharFuso()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
    }

    /// <summary>Data (dd/MM/yyyy) no fuso de Brasília.</summary>
    public static string Data(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Fuso).ToString("dd/MM/yyyy");

    public static string Rotulo(Sexo s) => s switch
    {
        Sexo.Feminino => "Feminino",
        Sexo.Masculino => "Masculino",
        Sexo.Outro => "Outro",
        Sexo.PrefiroNaoInformar => "Prefiro não informar",
        _ => s.ToString(),
    };
}
