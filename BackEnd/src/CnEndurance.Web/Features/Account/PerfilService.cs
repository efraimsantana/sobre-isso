using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Account;

/// <summary>
/// Ativação do segundo papel. O de atleta é livre; o de treinador NÃO é mais: passa pela solicitação
/// aprovada por um Admin (<see cref="SolicitacaoTreinadorService"/>, docs/PLANO-APROVACAO-TREINADOR.md).
/// </summary>
public sealed class PerfilService(AppDbContext db, UserManager<ApplicationUser> users, TimeProvider clock)
{
    /// <summary>Ativa o papel de atleta. Exige o consentimento de dados de saúde (LGPD), se ainda não houver.</summary>
    public async Task<bool> AtivarAtletaAsync(ApplicationUser user, bool consentimentoDadosSaude, CancellationToken ct = default)
    {
        if (user.ConsentimentoDadosSaudeEm is null)
        {
            if (!consentimentoDadosSaude) return false;
            user.ConsentimentoDadosSaudeEm = clock.GetUtcNow().UtcDateTime;
        }
        if (!await db.AthleteProfiles.AnyAsync(p => p.UserId == user.Id, ct))
            db.AthleteProfiles.Add(new AthleteProfile { UserId = user.Id });
        await db.SaveChangesAsync(ct);
        if (!await users.IsInRoleAsync(user, Roles.Athlete)) await users.AddToRoleAsync(user, Roles.Athlete);
        return true;
    }

    /// <summary>
    /// Ativa o papel de treinador, criando o perfil com um código de convite novo.
    /// Público só para a aprovação (<see cref="SolicitacaoTreinadorService.AprovarAsync"/>), o DevSeeder e os testes:
    /// nenhuma página deve chamá-lo diretamente (ativar treinador exige aprovação de um Admin).
    /// </summary>
    public async Task AtivarTreinadorAsync(ApplicationUser user, CancellationToken ct = default)
    {
        if (!await db.CoachProfiles.AnyAsync(p => p.UserId == user.Id, ct))
        {
            string codigo;
            do codigo = CodigoConvite.Gerar();
            while (await db.CoachProfiles.AnyAsync(p => p.CodigoConvite == codigo, ct));
            db.CoachProfiles.Add(new CoachProfile { UserId = user.Id, CodigoConvite = codigo });
            await db.SaveChangesAsync(ct);
        }
        if (!await users.IsInRoleAsync(user, Roles.Coach)) await users.AddToRoleAsync(user, Roles.Coach);
    }
}
