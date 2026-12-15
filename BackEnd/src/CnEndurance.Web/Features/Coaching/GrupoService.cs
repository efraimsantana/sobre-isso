using System.Text.RegularExpressions;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Coaching;

public sealed record GrupoResumo(Guid Id, string Nome, string? Cor, string? Descricao, int Membros);

/// <summary>
/// Grupos de atletas do treinador (§4.1, §5: somente o dono). Toda operação recebe o id do treinador logado
/// e filtra por ele — grupo de outro treinador se comporta como inexistente (null/false → 404).
/// Só atletas com vínculo ativo entram em grupos.
/// </summary>
public sealed partial class GrupoService(AppDbContext db, ICoachingAccess access)
{
    public const int NomeMax = 80;
    public const int DescricaoMax = 500;

    public async Task<IReadOnlyList<GrupoResumo>> ListarAsync(Guid coachId, CancellationToken ct = default) =>
        await db.AthleteGroups.AsNoTracking()
            .Where(g => g.CoachId == coachId)
            .OrderBy(g => g.Nome)
            .Select(g => new GrupoResumo(g.Id, g.Nome, g.Cor, g.Descricao, g.Membros.Count))
            .ToListAsync(ct);

    public Task<AthleteGroup?> ObterAsync(Guid coachId, Guid grupoId, CancellationToken ct = default) =>
        db.AthleteGroups.AsNoTracking().SingleOrDefaultAsync(g => g.Id == grupoId && g.CoachId == coachId, ct);

    public async Task<AthleteGroup> CriarAsync(Guid coachId, string nome, string? cor, string? descricao, CancellationToken ct = default)
    {
        var g = new AthleteGroup { CoachId = coachId };
        Preencher(g, nome, cor, descricao);
        db.AthleteGroups.Add(g);
        await db.SaveChangesAsync(ct);
        return g;
    }

    public async Task<bool> EditarAsync(Guid coachId, Guid grupoId, string nome, string? cor, string? descricao, CancellationToken ct = default)
    {
        var g = await db.AthleteGroups.SingleOrDefaultAsync(x => x.Id == grupoId && x.CoachId == coachId, ct);
        if (g is null) return false;
        Preencher(g, nome, cor, descricao);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> ExcluirAsync(Guid coachId, Guid grupoId, CancellationToken ct = default) =>
        await db.AthleteGroups.Where(g => g.Id == grupoId && g.CoachId == coachId).ExecuteDeleteAsync(ct) > 0;

    public enum MembroResultado { Ok, GrupoNaoEncontrado, AtletaSemVinculo, JaMembro }

    public async Task<MembroResultado> AdicionarAsync(Guid coachId, Guid grupoId, Guid athleteId, CancellationToken ct = default)
    {
        if (!await db.AthleteGroups.AnyAsync(g => g.Id == grupoId && g.CoachId == coachId, ct)) return MembroResultado.GrupoNaoEncontrado;
        if (!await access.IsActiveCoachOfAsync(coachId, athleteId, ct)) return MembroResultado.AtletaSemVinculo;
        if (await db.AthleteGroupMembers.AnyAsync(m => m.GroupId == grupoId && m.AthleteId == athleteId, ct)) return MembroResultado.JaMembro;
        db.AthleteGroupMembers.Add(new AthleteGroupMember { GroupId = grupoId, AthleteId = athleteId });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return MembroResultado.JaMembro; // inserção concorrente da mesma chave
        }
        return MembroResultado.Ok;
    }

    public async Task<bool> RemoverAsync(Guid coachId, Guid grupoId, Guid athleteId, CancellationToken ct = default) =>
        await db.AthleteGroupMembers
            .Where(m => m.GroupId == grupoId && m.AthleteId == athleteId && m.Group.CoachId == coachId)
            .ExecuteDeleteAsync(ct) > 0;

    /// <summary>Membros do grupo (só atletas ainda vinculados — defensivo) e atletas ativos que ainda não estão nele.</summary>
    public async Task<(IReadOnlyList<GrupoMembro> Membros, IReadOnlyList<GrupoMembro> Disponiveis)> MembrosAsync(
        Guid coachId, Guid grupoId, CancellationToken ct = default)
    {
        var ativos = await db.CoachingRelationships.AsNoTracking()
            .Where(r => r.CoachId == coachId && r.Status == CoachingStatus.Active)
            .OrderBy(r => r.Athlete.Nome)
            .Select(r => new GrupoMembro(r.AthleteId, r.Athlete.Nome, r.Athlete.FotoPerfilKey))
            .ToListAsync(ct);
        var membrosIds = await db.AthleteGroupMembers.AsNoTracking()
            .Where(m => m.GroupId == grupoId && m.Group.CoachId == coachId)
            .Select(m => m.AthleteId).ToListAsync(ct);
        return (ativos.Where(a => membrosIds.Contains(a.AthleteId)).ToList(),
                ativos.Where(a => !membrosIds.Contains(a.AthleteId)).ToList());
    }

    /// <summary>Grupos do treinador com indicação se o atleta participa (ficha do atleta).</summary>
    public async Task<IReadOnlyList<(GrupoTag Grupo, bool Membro)>> GruposDoAtletaAsync(Guid coachId, Guid athleteId, CancellationToken ct = default)
    {
        var linhas = await db.AthleteGroups.AsNoTracking()
            .Where(g => g.CoachId == coachId)
            .OrderBy(g => g.Nome)
            .Select(g => new { g.Id, g.Nome, g.Cor, Membro = g.Membros.Any(m => m.AthleteId == athleteId) })
            .ToListAsync(ct);
        return linhas.Select(l => (new GrupoTag(l.Id, l.Nome, l.Cor), l.Membro)).ToList();
    }

    private static void Preencher(AthleteGroup g, string nome, string? cor, string? descricao)
    {
        var n = VinculoRegras.Normalizar(nome, NomeMax) ?? throw new ArgumentException("Nome obrigatório.", nameof(nome));
        g.Nome = n;
        g.Cor = CorValida(cor);
        g.Descricao = VinculoRegras.Normalizar(descricao, DescricaoMax);
    }

    /// <summary>Aceita só "#RRGGBB" (input type=color); qualquer outra coisa vira null.</summary>
    public static string? CorValida(string? cor) =>
        cor is not null && CorRegex().IsMatch(cor.Trim()) ? cor.Trim().ToUpperInvariant() : null;

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex CorRegex();
}

public sealed record GrupoMembro(Guid AthleteId, string Nome, string? FotoKey);
