using System.Security.Claims;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Infrastructure.Auth;

/// <summary>
/// Acrescenta ao cookie claims usadas em toda tela (nome, unidade, tema), evitando ida ao banco por requisição.
/// Depois de alterar o perfil chame SignInManager.RefreshSignInAsync(user) para atualizar.
/// </summary>
public sealed class AppClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>(userManager, roleManager, options)
{
    public const string NomeClaim = "cn:nome";
    public const string UnidadeClaim = "cn:unidade";
    public const string TemaClaim = "cn:tema";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(NomeClaim, user.Nome));
        identity.AddClaim(new Claim(UnidadeClaim, user.UnidadeDistancia.ToString()));
        identity.AddClaim(new Claim(TemaClaim, user.Tema.ToString()));
        return identity;
    }
}
