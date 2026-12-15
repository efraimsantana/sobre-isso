using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CnEndurance.Web.Features.Account;

/// <summary>Dados informados pelo usuário ao pedir o perfil de treinador (copiados para o CoachProfile na aprovação).</summary>
public sealed record DadosSolicitacao(string? Bio, string? Cref, List<Modalidade> Modalidades, string? Especialidades, string? Mensagem);

/// <summary>Motivo do resultado de <see cref="SolicitacaoTreinadorService.SolicitarAsync"/>.</summary>
public enum MotivoSolicitar
{
    Ok,
    JaETreinador,
    EmailNaoConfirmado,
    JaPendente,
    /// <summary>Nenhuma modalidade ou modalidade não habilitada (<see cref="IModalidades"/>).</summary>
    ModalidadeInvalida,
    /// <summary>Texto acima do limite (bio 2000, CREF 30, especialidades 500, mensagem 1000).</summary>
    DadosInvalidos,
    UsuarioNaoEncontrado,
}

/// <summary>Resultado de <see cref="SolicitacaoTreinadorService.SolicitarAsync"/>; <see cref="Solicitacao"/> só no sucesso.</summary>
public sealed record ResultadoSolicitar(MotivoSolicitar Motivo, SolicitacaoTreinador? Solicitacao = null)
{
    public bool Ok => Motivo == MotivoSolicitar.Ok;

    /// <summary>Mensagem para o usuário (pt-BR).</summary>
    public string Mensagem => Motivo switch
    {
        MotivoSolicitar.Ok => "Solicitação enviada. Avisaremos quando for analisada.",
        MotivoSolicitar.JaETreinador => "Você já é treinador.",
        MotivoSolicitar.EmailNaoConfirmado => "Confirme seu e-mail antes de pedir o perfil de treinador.",
        MotivoSolicitar.JaPendente => "Você já tem uma solicitação em análise.",
        MotivoSolicitar.ModalidadeInvalida => "Escolha ao menos uma modalidade disponível.",
        MotivoSolicitar.DadosInvalidos => "Algum campo passou do tamanho máximo.",
        _ => "Usuário não encontrado.",
    };
}

/// <summary>Resultado de aprovar/recusar uma solicitação.</summary>
public enum ResultadoDecisao { Ok, NaoEncontrada, JaDecidida, Autoaprovacao, MotivoObrigatorio }

/// <summary>Solicitação na fila/histórico do admin.</summary>
public sealed record SolicitacaoItem(
    Guid Id, Guid UserId, string Nome, string? Email, string? FotoPerfilKey, DateTime CriadoEm,
    string? Bio, string? Cref, List<Modalidade> Modalidades, string? Especialidades, string? Mensagem,
    StatusSolicitacaoTreinador Status, DateTime? DecididoEm, string? DecididoPorNome, string? MotivoRecusa);

/// <summary>
/// Treinador na lista do admin. <see cref="AprovadoEm"/>/<see cref="AprovadoPorNome"/> vêm da última
/// solicitação aprovada; nulos = "anterior à aprovação". Só dados de cadastro e contagens (sem treinos/saúde).
/// </summary>
public sealed record TreinadorItem(
    Guid Id, string Nome, string? Email, string? FotoPerfilKey, string? Cref, List<Modalidade> Modalidades,
    bool AceitandoAlunos, int AtletasAtivos, int SolicitacoesPendentesDeAtletas, DateTime? AprovadoEm, string? AprovadoPorNome);

/// <summary>
/// Atleta de um treinador na tela do admin (/admin/treinadores/{id}/alunos). Só dados de cadastro e do
/// vínculo; treinos e dados de saúde não entram.
/// </summary>
public sealed record AlunoItem(
    Guid AtletaId, string Nome, string? Email, string? FotoPerfilKey, CoachingStatus Status, CoachingOrigem Origem,
    List<Modalidade> Modalidades, string? Foco, DateTime SolicitadoEm, DateTime? RespondidoEm, DateTime? EncerradoEm);

/// <summary>Treinador e seus atletas: ativos, pedidos pendentes e ex-alunos (vínculos encerrados).</summary>
public sealed record AlunosDoTreinador(
    Guid TreinadorId, string Nome, string? Email, string? FotoPerfilKey,
    IReadOnlyList<AlunoItem> Ativos, IReadOnlyList<AlunoItem> Pendentes, IReadOnlyList<AlunoItem> Encerrados);

/// <summary>Página de resultados (1-based).</summary>
public sealed record Pagina<T>(IReadOnlyList<T> Itens, int PaginaAtual, int TotalPaginas);

/// <summary>
/// Solicitação e aprovação do perfil de treinador (docs/PLANO-APROVACAO-TREINADOR.md §5). Quem chama
/// (páginas) garante que só Admin usa os métodos de decisão/listagem; aqui ficam as regras de negócio.
/// </summary>
public sealed class SolicitacaoTreinadorService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    PerfilService perfil,
    IModalidades modalidades,
    ISolicitacaoTreinadorNotifier notifier,
    TimeProvider clock)
{
    public const int TamanhoPagina = 20;
    public const int MotivoMax = 500;

    private DateTime Agora => clock.GetUtcNow().UtcDateTime;

    public async Task<ResultadoSolicitar> SolicitarAsync(Guid userId, DadosSolicitacao dados, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return new(MotivoSolicitar.UsuarioNaoEncontrado);

        var ehTreinador = await users.IsInRoleAsync(user, Roles.Coach);
        var temPendente = await db.SolicitacoesTreinador.AnyAsync(s => s.UserId == userId && s.Status == StatusSolicitacaoTreinador.Pendente, ct);
        var regra = SolicitacaoTreinadorRegras.PodeSolicitar(ehTreinador, user.EmailConfirmed, temPendente);
        if (regra != RegraSolicitar.Ok)
            return new(regra switch
            {
                RegraSolicitar.JaETreinador => MotivoSolicitar.JaETreinador,
                RegraSolicitar.EmailNaoConfirmado => MotivoSolicitar.EmailNaoConfirmado,
                _ => MotivoSolicitar.JaPendente,
            });

        var mods = (dados.Modalidades ?? []).Distinct().ToList();
        if (mods.Count == 0 || !mods.All(modalidades.EstaHabilitada)) return new(MotivoSolicitar.ModalidadeInvalida);

        string? bio = Limpar(dados.Bio), cref = Limpar(dados.Cref), esp = Limpar(dados.Especialidades), msg = Limpar(dados.Mensagem);
        if (bio?.Length > 2000 || cref?.Length > 30 || esp?.Length > 500 || msg?.Length > 1000)
            return new(MotivoSolicitar.DadosInvalidos);

        var s = new SolicitacaoTreinador
        {
            UserId = userId, Bio = bio, Cref = cref, Modalidades = mods, Especialidades = esp, Mensagem = msg,
            CriadoEm = Agora,
        };
        db.SolicitacoesTreinador.Add(s);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Corrida entre dois envios: o índice único parcial garante uma Pendente por usuário.
            db.Entry(s).State = EntityState.Detached;
            return new(MotivoSolicitar.JaPendente);
        }

        await notifier.SolicitacaoCriadaAsync(s, ct);
        return new(MotivoSolicitar.Ok, s);
    }

    /// <summary>Cancela a solicitação pendente do próprio usuário. False se não houver.</summary>
    public async Task<bool> CancelarAsync(Guid userId, CancellationToken ct = default)
    {
        var agora = Agora;
        var n = await db.SolicitacoesTreinador
            .Where(s => s.UserId == userId && s.Status == StatusSolicitacaoTreinador.Pendente)
            .ExecuteUpdateAsync(u => u
                .SetProperty(s => s.Status, StatusSolicitacaoTreinador.Cancelada)
                .SetProperty(s => s.DecididoEm, agora), ct);
        return n > 0;
    }

    /// <summary>Solicitação mais recente do usuário (para o card do perfil), ou null.</summary>
    public Task<SolicitacaoTreinador?> MinhaAsync(Guid userId, CancellationToken ct = default) =>
        db.SolicitacoesTreinador.AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CriadoEm).ThenByDescending(s => s.Id)
            .FirstOrDefaultAsync(ct);

    /// <summary>Fila do admin: pendentes, mais antigas primeiro.</summary>
    public async Task<IReadOnlyList<SolicitacaoItem>> PendentesAsync(CancellationToken ct = default) =>
        await Projetar(db.SolicitacoesTreinador.AsNoTracking()
                .Where(s => s.Status == StatusSolicitacaoTreinador.Pendente)
                .OrderBy(s => s.CriadoEm).ThenBy(s => s.Id))
            .ToListAsync(ct);

    /// <summary>Histórico do admin: decididas e canceladas, mais recentes primeiro. Busca por nome/e-mail.</summary>
    public async Task<Pagina<SolicitacaoItem>> HistoricoAsync(string? busca, int pagina, CancellationToken ct = default)
    {
        var q = db.SolicitacoesTreinador.AsNoTracking().Where(s => s.Status != StatusSolicitacaoTreinador.Pendente);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var padrao = Padrao(busca);
            q = q.Where(s => EF.Functions.ILike(s.User.Nome, padrao, "\\") || EF.Functions.ILike(s.User.Email!, padrao, "\\"));
        }
        var total = await q.CountAsync(ct);
        var (p, totalPaginas) = Paginar(pagina, total);
        var itens = await Projetar(q.OrderByDescending(s => s.DecididoEm ?? s.CriadoEm).ThenByDescending(s => s.Id)
                .Skip((p - 1) * TamanhoPagina).Take(TamanhoPagina))
            .ToListAsync(ct);
        return new(itens, p, totalPaginas);
    }

    /// <summary>
    /// Todos os usuários com papel Coach (inclusive os anteriores à aprovação), por nome. Busca por nome/e-mail.
    /// </summary>
    public async Task<Pagina<TreinadorItem>> TreinadoresAsync(string? busca, int pagina, CancellationToken ct = default)
    {
        var coachRoleId = db.Roles.Where(r => r.NormalizedName == Roles.Coach.ToUpperInvariant()).Select(r => r.Id);
        var q = db.Users.AsNoTracking().Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id && coachRoleId.Contains(ur.RoleId)));
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var padrao = Padrao(busca);
            q = q.Where(u => EF.Functions.ILike(u.Nome, padrao, "\\") || EF.Functions.ILike(u.Email!, padrao, "\\"));
        }
        var total = await q.CountAsync(ct);
        var (p, totalPaginas) = Paginar(pagina, total);
        var usuarios = await q.OrderBy(u => u.Nome).ThenBy(u => u.Id)
            .Skip((p - 1) * TamanhoPagina).Take(TamanhoPagina)
            .Select(u => new { u.Id, u.Nome, u.Email, u.FotoPerfilKey })
            .ToListAsync(ct);
        var ids = usuarios.Select(u => u.Id).ToList();

        var perfis = await db.CoachProfiles.AsNoTracking().Where(c => ids.Contains(c.UserId))
            .Select(c => new { c.UserId, c.Cref, c.Modalidades, c.AceitandoAlunos })
            .ToDictionaryAsync(c => c.UserId, ct);
        var vinculos = await db.CoachingRelationships.AsNoTracking()
            .Where(r => ids.Contains(r.CoachId) && (r.Status == CoachingStatus.Active || r.Status == CoachingStatus.Pending))
            .GroupBy(r => new { r.CoachId, r.Status })
            .Select(g => new { g.Key.CoachId, g.Key.Status, Qtd = g.Count() })
            .ToListAsync(ct);
        var aprovacoes = (await db.SolicitacoesTreinador.AsNoTracking()
                .Where(s => ids.Contains(s.UserId) && s.Status == StatusSolicitacaoTreinador.Aprovada)
                .Select(s => new { s.UserId, s.DecididoEm, DecididoPorNome = s.DecididoPor == null ? null : s.DecididoPor.Nome })
                .ToListAsync(ct))
            .GroupBy(s => s.UserId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.DecididoEm).First());

        int Contar(Guid id, CoachingStatus st) => vinculos.Where(v => v.CoachId == id && v.Status == st).Sum(v => v.Qtd);

        var itens = usuarios.Select(u =>
        {
            perfis.TryGetValue(u.Id, out var pf);
            aprovacoes.TryGetValue(u.Id, out var ap);
            return new TreinadorItem(u.Id, u.Nome, u.Email, u.FotoPerfilKey, pf?.Cref, pf?.Modalidades ?? [],
                pf?.AceitandoAlunos ?? false, Contar(u.Id, CoachingStatus.Active), Contar(u.Id, CoachingStatus.Pending),
                ap?.DecididoEm, ap?.DecididoPorNome);
        }).ToList();
        return new(itens, p, totalPaginas);
    }

    /// <summary>
    /// Aprova: numa transação marca Aprovada (só se ainda Pendente — quem perde a corrida recebe JaDecidida),
    /// ativa o papel Coach e copia bio, CREF, modalidades e especialidades para o CoachProfile. Notifica após o commit.
    /// </summary>
    public async Task<ResultadoDecisao> AprovarAsync(Guid solicitacaoId, Guid adminId, CancellationToken ct = default)
    {
        var s = await db.SolicitacoesTreinador.AsNoTracking().FirstOrDefaultAsync(x => x.Id == solicitacaoId, ct);
        if (s is null) return ResultadoDecisao.NaoEncontrada;
        var regra = Decidir(s, adminId);
        if (regra != ResultadoDecisao.Ok) return regra;

        var user = await users.FindByIdAsync(s.UserId.ToString());
        if (user is null) return ResultadoDecisao.NaoEncontrada;

        var agora = Agora;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            if (!await MarcarDecididaAsync(solicitacaoId, StatusSolicitacaoTreinador.Aprovada, adminId, agora, null, ct))
                return ResultadoDecisao.JaDecidida; // dispose sem commit = rollback

            await perfil.AtivarTreinadorAsync(user, ct);
            var cp = await db.CoachProfiles.FirstAsync(c => c.UserId == s.UserId, ct);
            cp.Bio = s.Bio;
            cp.Cref = s.Cref;
            cp.Modalidades = [.. s.Modalidades];
            cp.Especialidades = s.Especialidades;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        s.Status = StatusSolicitacaoTreinador.Aprovada;
        s.DecididoEm = agora;
        s.DecididoPorId = adminId;
        await notifier.AprovadaAsync(s, ct);
        return ResultadoDecisao.Ok;
    }

    /// <summary>Recusa com motivo obrigatório (trim, até 500). Mesma regra de concorrência da aprovação.</summary>
    public async Task<ResultadoDecisao> RecusarAsync(Guid solicitacaoId, Guid adminId, string motivo, CancellationToken ct = default)
    {
        var texto = motivo?.Trim() ?? "";
        if (texto.Length == 0) return ResultadoDecisao.MotivoObrigatorio;
        if (texto.Length > MotivoMax) texto = texto[..MotivoMax];

        var s = await db.SolicitacoesTreinador.AsNoTracking().FirstOrDefaultAsync(x => x.Id == solicitacaoId, ct);
        if (s is null) return ResultadoDecisao.NaoEncontrada;
        var regra = Decidir(s, adminId);
        if (regra != ResultadoDecisao.Ok) return regra;

        var agora = Agora;
        if (!await MarcarDecididaAsync(solicitacaoId, StatusSolicitacaoTreinador.Recusada, adminId, agora, texto, ct))
            return ResultadoDecisao.JaDecidida;

        s.Status = StatusSolicitacaoTreinador.Recusada;
        s.DecididoEm = agora;
        s.DecididoPorId = adminId;
        s.MotivoRecusa = texto;
        await notifier.RecusadaAsync(s, ct);
        return ResultadoDecisao.Ok;
    }

    private static ResultadoDecisao Decidir(SolicitacaoTreinador s, Guid adminId) =>
        SolicitacaoTreinadorRegras.PodeDecidir(s.Status, s.UserId, adminId) switch
        {
            RegraDecidir.Ok => ResultadoDecisao.Ok,
            RegraDecidir.Autoaprovacao => ResultadoDecisao.Autoaprovacao,
            _ => ResultadoDecisao.JaDecidida,
        };

    /// <summary>UPDATE ... WHERE status = 'Pendente': só um admin vence a corrida.</summary>
    private async Task<bool> MarcarDecididaAsync(Guid id, StatusSolicitacaoTreinador status, Guid adminId, DateTime agora, string? motivo, CancellationToken ct) =>
        await db.SolicitacoesTreinador
            .Where(x => x.Id == id && x.Status == StatusSolicitacaoTreinador.Pendente)
            .ExecuteUpdateAsync(u => u
                .SetProperty(x => x.Status, status)
                .SetProperty(x => x.DecididoEm, agora)
                .SetProperty(x => x.DecididoPorId, adminId)
                .SetProperty(x => x.MotivoRecusa, motivo), ct) == 1;

    private IQueryable<SolicitacaoItem> Projetar(IQueryable<SolicitacaoTreinador> q) =>
        q.Select(s => new SolicitacaoItem(
            s.Id, s.UserId, s.User.Nome, s.User.Email, s.User.FotoPerfilKey, s.CriadoEm,
            s.Bio, s.Cref, s.Modalidades, s.Especialidades, s.Mensagem,
            s.Status, s.DecididoEm, s.DecididoPor == null ? null : s.DecididoPor.Nome, s.MotivoRecusa));

    /// <summary>
    /// Atletas do treinador para o admin: vínculos ativos, pendentes e encerrados (Ended). Recusados e
    /// cancelados ficam de fora. Nulo se o usuário não existe ou não é treinador.
    /// </summary>
    public async Task<AlunosDoTreinador?> AlunosAsync(Guid coachId, CancellationToken ct = default)
    {
        var coachRoleId = db.Roles.Where(r => r.NormalizedName == Roles.Coach.ToUpperInvariant()).Select(r => r.Id);
        var treinador = await db.Users.AsNoTracking()
            .Where(u => u.Id == coachId && db.UserRoles.Any(ur => ur.UserId == u.Id && coachRoleId.Contains(ur.RoleId)))
            .Select(u => new { u.Id, u.Nome, u.Email, u.FotoPerfilKey })
            .SingleOrDefaultAsync(ct);
        if (treinador is null) return null;

        var alunos = await db.CoachingRelationships.AsNoTracking()
            .Where(r => r.CoachId == coachId
                && (r.Status == CoachingStatus.Active || r.Status == CoachingStatus.Pending || r.Status == CoachingStatus.Ended))
            .OrderBy(r => r.Athlete.Nome).ThenBy(r => r.AthleteId).ThenByDescending(r => r.SolicitadoEm)
            .Select(r => new AlunoItem(r.AthleteId, r.Athlete.Nome, r.Athlete.Email, r.Athlete.FotoPerfilKey, r.Status, r.Origem,
                r.Modalidades, r.Foco, r.SolicitadoEm, r.RespondidoEm, r.EncerradoEm))
            .ToListAsync(ct);

        var ativos = alunos.Where(a => a.Status == CoachingStatus.Active).ToList();
        var pendentes = alunos.Where(a => a.Status == CoachingStatus.Pending).ToList();
        // Ex-aluno que voltou (ativo/pendente) não se repete; de vários vínculos encerrados, só o mais recente.
        var correntes = ativos.Concat(pendentes).Select(a => a.AtletaId).ToHashSet();
        var encerrados = alunos.Where(a => a.Status == CoachingStatus.Ended && !correntes.Contains(a.AtletaId))
            .GroupBy(a => a.AtletaId)
            .Select(g => g.OrderByDescending(a => a.EncerradoEm ?? a.SolicitadoEm).First())
            .ToList();
        return new(treinador.Id, treinador.Nome, treinador.Email, treinador.FotoPerfilKey, ativos, pendentes, encerrados);
    }

    private static string Padrao(string busca) => "%" + CoachingQueries.EscaparLike(busca.Trim()) + "%";

    private static (int Pagina, int TotalPaginas) Paginar(int pagina, int total)
    {
        var totalPaginas = Math.Max(1, (total + TamanhoPagina - 1) / TamanhoPagina);
        return (Math.Clamp(pagina, 1, totalPaginas), totalPaginas);
    }

    private static string? Limpar(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
