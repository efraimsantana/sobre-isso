using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Coaching;

public sealed record TreinadorResumo(Guid Id, string Nome, string? FotoKey, string? Bio, string? Cref, string? Especialidades,
    string Cor, bool AceitandoAlunos);

public sealed record VinculoItem(Guid Id, Guid OutroId, string OutroNome, string? OutroFotoKey, string? Cor, CoachingStatus Status,
    CoachingOrigem Origem, string? Foco, string? Mensagem, DateTime SolicitadoEm, DateTime? RespondidoEm, DateTime? EncerradoEm);

public sealed record AtletaItem(Guid VinculoId, Guid AthleteId, string Nome, string? FotoKey, string? Foco, DateTime DesdeEm,
    IReadOnlyList<GrupoTag> Grupos);

public sealed record GrupoTag(Guid Id, string Nome, string? Cor);

/// <summary>Consultas de leitura da feature (sempre filtradas pelo usuário logado).</summary>
public sealed class CoachingQueries(AppDbContext db, ICoachingAccess access)
{
    public const int LimiteBusca = 30;

    /// <summary>
    /// Busca de treinador por nome ou especialidade. Só aparece quem está aceitando alunos, tem o papel
    /// de treinador e e-mail confirmado (§4.1: mitigação de abuso). O próprio usuário não aparece.
    /// </summary>
    public async Task<IReadOnlyList<TreinadorResumo>> BuscarTreinadoresAsync(string? termo, Guid usuarioId, CancellationToken ct = default)
    {
        var coachRoleId = db.Roles.Where(r => r.NormalizedName == Roles.Coach.ToUpperInvariant()).Select(r => r.Id);
        var q = db.CoachProfiles.AsNoTracking()
            .Where(c => c.AceitandoAlunos && c.User.EmailConfirmed && c.UserId != usuarioId
                        && db.UserRoles.Any(ur => ur.UserId == c.UserId && coachRoleId.Contains(ur.RoleId)));

        if (!string.IsNullOrWhiteSpace(termo))
        {
            var padrao = "%" + EscaparLike(termo.Trim()) + "%";
            q = q.Where(c => EF.Functions.ILike(c.User.Nome, padrao, "\\")
                             || (c.Especialidades != null && EF.Functions.ILike(c.Especialidades, padrao, "\\")));
        }

        return await q.OrderBy(c => c.User.Nome).Take(LimiteBusca)
            .Select(c => new TreinadorResumo(c.UserId, c.User.Nome, c.User.FotoPerfilKey, c.Bio, c.Cref, c.Especialidades,
                c.CorNoCalendario, c.AceitandoAlunos))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Perfil de um treinador visto por <paramref name="usuarioId"/>: visível se estiver na busca
    /// (aceitando alunos e e-mail confirmado) ou se já houver qualquer vínculo entre os dois. Senão null (→ 404).
    /// </summary>
    public async Task<TreinadorResumo?> TreinadorVisivelAsync(Guid coachId, Guid usuarioId, CancellationToken ct = default)
    {
        var temVinculo = await db.CoachingRelationships.AnyAsync(r => r.CoachId == coachId && r.AthleteId == usuarioId, ct);
        return await db.CoachProfiles.AsNoTracking()
            .Where(c => c.UserId == coachId && (temVinculo || (c.AceitandoAlunos && c.User.EmailConfirmed)))
            .Select(c => new TreinadorResumo(c.UserId, c.User.Nome, c.User.FotoPerfilKey, c.Bio, c.Cref, c.Especialidades,
                c.CorNoCalendario, c.AceitandoAlunos))
            .SingleOrDefaultAsync(ct);
    }

    /// <summary>Treinador dono do código de convite (e-mail confirmado). Null se o código não existe (→ 404).</summary>
    public Task<TreinadorResumo?> TreinadorPorConviteAsync(string codigo, CancellationToken ct = default)
    {
        var c = (codigo ?? "").Trim().ToUpperInvariant();
        return db.CoachProfiles.AsNoTracking()
            .Where(p => p.CodigoConvite == c && p.User.EmailConfirmed)
            .Select(p => new TreinadorResumo(p.UserId, p.User.Nome, p.User.FotoPerfilKey, p.Bio, p.Cref, p.Especialidades,
                p.CorNoCalendario, p.AceitandoAlunos))
            .SingleOrDefaultAsync(ct);
    }

    /// <summary>Vínculos do atleta (todos os status), mais recentes primeiro.</summary>
    public async Task<IReadOnlyList<VinculoItem>> VinculosDoAtletaAsync(Guid athleteId, CancellationToken ct = default) =>
        await db.CoachingRelationships.AsNoTracking()
            .Where(r => r.AthleteId == athleteId)
            .OrderByDescending(r => r.SolicitadoEm)
            .Select(r => new VinculoItem(r.Id, r.CoachId, r.Coach.Nome, r.Coach.FotoPerfilKey,
                r.Coach.CoachProfile != null ? r.Coach.CoachProfile.CorNoCalendario : null,
                r.Status, r.Origem, r.Foco, r.MensagemSolicitacao, r.SolicitadoEm, r.RespondidoEm, r.EncerradoEm))
            .ToListAsync(ct);

    /// <summary>Solicitações pendentes recebidas pelo treinador.</summary>
    public async Task<IReadOnlyList<VinculoItem>> PendentesDoTreinadorAsync(Guid coachId, CancellationToken ct = default) =>
        await db.CoachingRelationships.AsNoTracking()
            .Where(r => r.CoachId == coachId && r.Status == CoachingStatus.Pending)
            .OrderBy(r => r.SolicitadoEm)
            .Select(r => new VinculoItem(r.Id, r.AthleteId, r.Athlete.Nome, r.Athlete.FotoPerfilKey, null,
                r.Status, r.Origem, r.Foco, r.MensagemSolicitacao, r.SolicitadoEm, r.RespondidoEm, r.EncerradoEm))
            .ToListAsync(ct);

    /// <summary>Atletas com vínculo ativo do treinador, opcionalmente só de um grupo dele.</summary>
    public async Task<IReadOnlyList<AtletaItem>> AtletasAtivosAsync(Guid coachId, Guid? grupoId = null, CancellationToken ct = default)
    {
        var q = db.CoachingRelationships.AsNoTracking()
            .Where(r => r.CoachId == coachId && r.Status == CoachingStatus.Active);
        if (grupoId is Guid g)
            q = q.Where(r => db.AthleteGroupMembers.Any(m => m.GroupId == g && m.Group.CoachId == coachId && m.AthleteId == r.AthleteId));

        var linhas = await q.OrderBy(r => r.Athlete.Nome)
            .Select(r => new { r.Id, r.AthleteId, r.Athlete.Nome, r.Athlete.FotoPerfilKey, r.Foco, Desde = r.RespondidoEm ?? r.SolicitadoEm })
            .ToListAsync(ct);

        var ids = linhas.Select(l => l.AthleteId).ToList();
        var grupos = await db.AthleteGroupMembers.AsNoTracking()
            .Where(m => m.Group.CoachId == coachId && ids.Contains(m.AthleteId))
            .Select(m => new { m.AthleteId, Tag = new GrupoTag(m.GroupId, m.Group.Nome, m.Group.Cor) })
            .ToListAsync(ct);

        return linhas.Select(l => new AtletaItem(l.Id, l.AthleteId, l.Nome, l.FotoPerfilKey, l.Foco, l.Desde,
                grupos.Where(x => x.AthleteId == l.AthleteId).Select(x => x.Tag).OrderBy(t => t.Nome).ToList()))
            .ToList();
    }

    /// <summary>Ficha básica do atleta para o treinador. Null se não houver vínculo ativo (→ 404).</summary>
    public async Task<FichaAtleta?> FichaAsync(Guid coachId, Guid athleteId, CancellationToken ct = default)
    {
        if (!await access.IsActiveCoachOfAsync(coachId, athleteId, ct)) return null;
        var rel = await db.CoachingRelationships.AsNoTracking()
            .SingleAsync(r => r.CoachId == coachId && r.AthleteId == athleteId && r.Status == CoachingStatus.Active, ct);
        var user = await db.Users.AsNoTracking().Include(u => u.AthleteProfile).SingleAsync(u => u.Id == athleteId, ct);
        var outros = await db.CoachingRelationships.AsNoTracking()
            .Where(r => r.AthleteId == athleteId && r.Status == CoachingStatus.Active && r.CoachId != coachId)
            .Select(r => r.Coach.Nome).ToListAsync(ct);
        return new FichaAtleta(rel, user, outros);
    }

    /// <summary>Escapa % _ e \ para ILIKE.</summary>
    public static string EscaparLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}

public sealed record FichaAtleta(CoachingRelationship Vinculo, ApplicationUser Atleta, IReadOnlyList<string> OutrosTreinadores);
