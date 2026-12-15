using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CnEndurance.Web.Features.Coaching;

public enum SolicitacaoErro
{
    Nenhum,
    /// <summary>Treinador não pode se vincular a si mesmo.</summary>
    SiMesmo,
    /// <summary>Quem pede precisa ter o papel de atleta.</summary>
    NaoEhAtleta,
    /// <summary>Treinador inexistente, sem e-mail confirmado ou (na busca) não aceitando alunos.</summary>
    TreinadorIndisponivel,
    /// <summary>Já existe solicitação pendente ou vínculo ativo com este treinador.</summary>
    JaExiste,
}

public sealed record SolicitacaoResultado(SolicitacaoErro Erro, CoachingRelationship? Vinculo)
{
    public bool Ok => Erro == SolicitacaoErro.Nenhum;

    public string Mensagem => Erro switch
    {
        SolicitacaoErro.Nenhum => "Solicitação enviada! Assim que o treinador responder, você fica sabendo.",
        SolicitacaoErro.SiMesmo => "Erro: você não pode ser seu próprio aluno.",
        SolicitacaoErro.NaoEhAtleta => "Erro: ative o perfil de atleta para pedir um treinador.",
        SolicitacaoErro.TreinadorIndisponivel => "Erro: este treinador não está recebendo alunos agora.",
        SolicitacaoErro.JaExiste => "Erro: você já tem uma solicitação ou vínculo ativo com este treinador.",
        _ => "Erro inesperado.",
    };
}

/// <summary>Resultado de uma ação sobre um vínculo: NaoEncontrado vira 404 nas páginas.</summary>
public enum AcaoResultado { Ok, NaoEncontrado, Invalida }

/// <summary>
/// Ciclo do vínculo atleta ↔ treinador (§4.1, §5). Toda consulta é filtrada pelo usuário que age:
/// um id de vínculo de outra pessoa resulta em <see cref="AcaoResultado.NaoEncontrado"/>.
/// </summary>
public sealed class VinculoService(AppDbContext db, ICoachingNotifier notifier, TimeProvider clock)
{
    /// <summary>Atleta pede para treinar com o treinador (pela busca ou pelo link de convite).</summary>
    public async Task<SolicitacaoResultado> SolicitarAsync(Guid athleteId, Guid coachId, string? foco, string? mensagem,
        CoachingOrigem origem, CancellationToken ct = default)
    {
        if (athleteId == coachId) return new(SolicitacaoErro.SiMesmo, null);
        if (!await TemPapelAsync(athleteId, Roles.Athlete, ct)) return new(SolicitacaoErro.NaoEhAtleta, null);

        var coach = await db.CoachProfiles.AsNoTracking()
            .Where(c => c.UserId == coachId && c.User.EmailConfirmed)
            .Select(c => new { c.AceitandoAlunos })
            .SingleOrDefaultAsync(ct);
        // Convite é um pedido explícito do treinador: vale mesmo com "aceitando alunos" desligado.
        if (coach is null || !await TemPapelAsync(coachId, Roles.Coach, ct)
            || (origem == CoachingOrigem.Busca && !coach.AceitandoAlunos))
            return new(SolicitacaoErro.TreinadorIndisponivel, null);

        if (await db.CoachingRelationships.AnyAsync(r => r.AthleteId == athleteId && r.CoachId == coachId
                && (r.Status == CoachingStatus.Pending || r.Status == CoachingStatus.Active), ct))
            return new(SolicitacaoErro.JaExiste, null);

        var rel = new CoachingRelationship
        {
            AthleteId = athleteId,
            CoachId = coachId,
            Status = CoachingStatus.Pending,
            Origem = origem,
            Foco = VinculoRegras.Normalizar(foco, VinculoRegras.FocoMax),
            MensagemSolicitacao = VinculoRegras.Normalizar(mensagem, VinculoRegras.MensagemMax),
            SolicitadoEm = clock.GetUtcNow().UtcDateTime,
        };
        db.CoachingRelationships.Add(rel);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Corrida entre duas solicitações simultâneas: o índice único parcial garante uma só.
            db.Entry(rel).State = EntityState.Detached;
            return new(SolicitacaoErro.JaExiste, null);
        }

        await notifier.SolicitacaoRecebidaAsync(rel, ct);
        return new(SolicitacaoErro.Nenhum, rel);
    }

    public Task<AcaoResultado> AceitarAsync(Guid coachId, Guid relId, CancellationToken ct = default) =>
        AplicarAsync(relId, coachId, LadoVinculo.Treinador, AcaoVinculo.Aceitar, ct);

    public Task<AcaoResultado> RecusarAsync(Guid coachId, Guid relId, CancellationToken ct = default) =>
        AplicarAsync(relId, coachId, LadoVinculo.Treinador, AcaoVinculo.Recusar, ct);

    public Task<AcaoResultado> CancelarAsync(Guid athleteId, Guid relId, CancellationToken ct = default) =>
        AplicarAsync(relId, athleteId, LadoVinculo.Atleta, AcaoVinculo.Cancelar, ct);

    /// <summary>Encerra um vínculo ativo — o atleta ou o treinador. O atleta sai dos grupos daquele treinador.</summary>
    public async Task<AcaoResultado> EncerrarAsync(Guid userId, Guid relId, CancellationToken ct = default)
    {
        var rel = await db.CoachingRelationships.SingleOrDefaultAsync(r => r.Id == relId && (r.AthleteId == userId || r.CoachId == userId), ct);
        if (rel is null) return AcaoResultado.NaoEncontrado;
        var lado = rel.CoachId == userId ? LadoVinculo.Treinador : LadoVinculo.Atleta;
        return await AplicarAsync(rel, userId, lado, AcaoVinculo.Encerrar, ct);
    }

    private async Task<AcaoResultado> AplicarAsync(Guid relId, Guid userId, LadoVinculo lado, AcaoVinculo acao, CancellationToken ct)
    {
        var rel = await db.CoachingRelationships.SingleOrDefaultAsync(r => r.Id == relId
            && (lado == LadoVinculo.Treinador ? r.CoachId == userId : r.AthleteId == userId), ct);
        return rel is null ? AcaoResultado.NaoEncontrado : await AplicarAsync(rel, userId, lado, acao, ct);
    }

    private async Task<AcaoResultado> AplicarAsync(CoachingRelationship rel, Guid userId, LadoVinculo lado, AcaoVinculo acao, CancellationToken ct)
    {
        if (!VinculoRegras.PodeAplicar(rel.Status, acao, lado)) return AcaoResultado.Invalida;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        VinculoRegras.Aplicar(rel, acao, lado, clock.GetUtcNow().UtcDateTime);
        if (acao == AcaoVinculo.Encerrar)
        {
            // §4.1: ao encerrar o vínculo o atleta sai dos grupos do treinador.
            await db.AthleteGroupMembers
                .Where(m => m.AthleteId == rel.AthleteId && m.Group.CoachId == rel.CoachId)
                .ExecuteDeleteAsync(ct);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (acao == AcaoVinculo.Encerrar) await notifier.VinculoEncerradoAsync(rel, userId, ct);
        else if (acao is AcaoVinculo.Aceitar or AcaoVinculo.Recusar) await notifier.SolicitacaoRespondidaAsync(rel, ct);
        return AcaoResultado.Ok;
    }

    private Task<bool> TemPapelAsync(Guid userId, string role, CancellationToken ct) =>
        db.UserRoles.AnyAsync(ur => ur.UserId == userId
            && db.Roles.Any(r => r.Id == ur.RoleId && r.NormalizedName == role.ToUpperInvariant()), ct);
}
