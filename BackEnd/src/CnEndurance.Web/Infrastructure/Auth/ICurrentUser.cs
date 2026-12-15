using System.Security.Claims;
using CnEndurance.Web.Domain;

namespace CnEndurance.Web.Infrastructure.Auth;

/// <summary>Modo de uso atual para quem tem os dois papéis (seletor "Modo Atleta" / "Modo Treinador").</summary>
public enum ModoUso { Atleta, Treinador }

/// <summary>Usuário logado na requisição atual. Use isto em vez de ler claims na mão.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    /// <summary>Id do usuário logado. Lança se não autenticado — use em páginas com [Authorize].</summary>
    Guid Id { get; }
    Guid? IdOrNull { get; }
    string? Email { get; }
    string? Nome { get; }
    /// <summary>Preferência de unidade (padrão Km) — use com UnitFormatter.</summary>
    UnidadeDistancia Unidade { get; }
    Tema Tema { get; }
    bool IsAthlete { get; }
    bool IsCoach { get; }
    /// <summary>Papel de gestão (aprova treinadores). Independe do modo de uso.</summary>
    bool IsAdmin { get; }
    /// <summary>Modo atual: cookie "cn_modo" quando tem os dois papéis; senão o único papel. Null se sem papel.</summary>
    ModoUso? Modo { get; }
    ClaimsPrincipal Principal { get; }
}

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string ModoCookie = "cn_modo";

    public ClaimsPrincipal Principal => accessor.HttpContext?.User ?? new ClaimsPrincipal();
    public bool IsAuthenticated => Principal.Identity?.IsAuthenticated == true;
    public Guid? IdOrNull => Guid.TryParse(Principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    public Guid Id => IdOrNull ?? throw new InvalidOperationException("Usuário não autenticado.");
    public string? Email => Principal.FindFirstValue(ClaimTypes.Email);
    public string? Nome => Principal.FindFirstValue(AppClaimsPrincipalFactory.NomeClaim);
    public UnidadeDistancia Unidade =>
        Enum.TryParse<UnidadeDistancia>(Principal.FindFirstValue(AppClaimsPrincipalFactory.UnidadeClaim), out var u) ? u : UnidadeDistancia.Km;
    public Tema Tema =>
        Enum.TryParse<Tema>(Principal.FindFirstValue(AppClaimsPrincipalFactory.TemaClaim), out var t) ? t : Tema.Escuro;
    public bool IsAthlete => Principal.IsInRole(Roles.Athlete);
    public bool IsCoach => Principal.IsInRole(Roles.Coach);
    public bool IsAdmin => Principal.IsInRole(Roles.Admin);

    public ModoUso? Modo
    {
        get
        {
            if (IsAthlete && IsCoach)
            {
                var cookie = accessor.HttpContext?.Request.Cookies[ModoCookie];
                return Enum.TryParse<ModoUso>(cookie, out var m) ? m : ModoUso.Atleta;
            }
            if (IsCoach) return ModoUso.Treinador;
            if (IsAthlete) return ModoUso.Atleta;
            return null;
        }
    }
}
