using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Privacy;

/// <summary>LGPD: exportação (JSON + fotos em ZIP) e exclusão de conta.</summary>
public interface IPrivacyService
{
    /// <summary>Escreve no <paramref name="destino"/> um ZIP com <c>dados.json</c> e <c>fotos/…</c> do usuário.</summary>
    Task ExportAsync(Guid userId, Stream destino, CancellationToken ct = default);

    /// <summary>
    /// Exclui a conta: encerra vínculos, apaga os dados do usuário e os objetos no storage. Se outros usuários
    /// dependem de registros dele (treinos que prescreveu para atletas, avaliações, provas cadastradas para
    /// atletas), o usuário é ANONIMIZADO (sem nome, e-mail, senha ou papéis) em vez de removido, para preservar o
    /// histórico dos atletas (§5). Retorna o resultado.
    /// </summary>
    Task<ExclusaoResultado> DeleteAccountAsync(Guid userId, CancellationToken ct = default);
}

public sealed record ExclusaoResultado(bool Anonimizado, int ObjetosApagados);

public sealed class PrivacyService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    IFileStorage storage,
    INotificationService notifications,
    ILogger<PrivacyService> logger) : IPrivacyService
{
    public const string ArquivoDados = "dados.json";
    public const string EmailAnonimoDominio = "excluido.invalid";

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // ------------------------------------------------------------------ Exportação

    public async Task ExportAsync(Guid userId, Stream destino, CancellationToken ct = default)
    {
        var dados = await MontarExportacaoAsync(userId, ct);
        using var zip = new ZipArchive(destino, ZipArchiveMode.Create, leaveOpen: true);

        var entrada = zip.CreateEntry(ArquivoDados, CompressionLevel.Optimal);
        await using (var s = entrada.Open())
            await JsonSerializer.SerializeAsync(s, dados.Dados, Json, ct);

        foreach (var (key, nome) in dados.Fotos)
        {
            try
            {
                await using var foto = await storage.OpenReadAsync(key, ct);
                var e = zip.CreateEntry(nome, CompressionLevel.NoCompression); // JPEG já é comprimido
                await using var s = e.Open();
                await foto.CopyToAsync(s, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Foto {Key} não encontrada na exportação do usuário {UserId}", key, userId);
            }
        }
    }

    internal sealed record Exportacao(object Dados, List<(string Key, string Nome)> Fotos);

    internal async Task<Exportacao> MontarExportacaoAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId, ct);
        var roles = await users.GetRolesAsync(user);

        var athleteProfile = await db.AthleteProfiles.AsNoTracking().Where(p => p.UserId == userId)
            .Select(p => new { p.Objetivo, p.NivelExperiencia, p.Sexo, p.PesoKg, p.ObservacoesSaude }).FirstOrDefaultAsync(ct);
        var coachProfile = await db.CoachProfiles.AsNoTracking().Where(p => p.UserId == userId)
            .Select(p => new { p.Bio, p.Cref, p.Modalidades, p.Especialidades, p.CodigoConvite, p.AceitandoAlunos, p.ModeloZonasPadrao, p.CorNoCalendario })
            .FirstOrDefaultAsync(ct);
        var zonas = await db.AthleteZones.AsNoTracking().Where(z => z.AthleteId == userId)
            .Select(z => new { z.Modalidade, z.PaceLimiarSegKm, z.FtpWatts, z.CssSeg100m, z.FcLimiar, z.FcMax, z.FcRepouso, z.MetodoFc, z.Zonas, z.AtualizadoEm })
            .ToListAsync(ct);

        var vinculos = await db.CoachingRelationships.AsNoTracking()
            .Where(r => r.AthleteId == userId || r.CoachId == userId)
            .OrderBy(r => r.SolicitadoEm)
            .Select(r => new
            {
                r.Id,
                Papel = r.AthleteId == userId ? "Atleta" : "Treinador",
                // Da outra parte, só o nome (dados pessoais de terceiros ficam de fora).
                OutraParte = r.AthleteId == userId ? r.Coach.Nome : r.Athlete.Nome,
                r.Status, r.Origem, r.Modalidades, r.Foco, r.MensagemSolicitacao, r.SolicitadoEm, r.RespondidoEm, r.EncerradoEm,
            }).ToListAsync(ct);

        // Atleta: treinos recebidos (e os cadastrados por ele) com execução, avaliação, conversa e fotos.
        var treinos = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.AthleteId == userId)
            .OrderBy(w => w.Data).ThenBy(w => w.Ordem)
            .Select(w => new
            {
                w.Id, w.Data, w.Ordem, w.Modalidade, w.Nome, w.Tipo, w.Descricao, w.Estrutura, w.Customizado, w.NotaDoTreinador, w.Status,
                // Treino próprio (CoachId == AthleteId): cadastrado pelo atleta, sem treinador.
                CadastradoPorMim = w.CoachId == w.AthleteId,
                Treinador = w.CoachId == w.AthleteId ? null : w.Coach.Nome,
                w.CriadoEm,
                Execucao = w.Execution == null ? null : new
                {
                    w.Execution.ConcluidoEm, w.Execution.DistanciaRealM, w.Execution.DuracaoRealSeg, w.Execution.PaceMedioSegKm, w.Execution.FcMedia,
                    w.Execution.Rpe, w.Execution.Sensacao, w.Execution.TeveDor, w.Execution.DorLocal, w.Execution.DorIntensidade,
                    w.Execution.Comentario, w.Execution.CargaSrpe, w.Execution.MetricasEspecificas, w.Execution.LinkAtividadeExterna, w.Execution.FonteDados,
                },
                Avaliacao = w.Review == null ? null : new { w.Review.Nota, w.Review.ComentarioAvaliacao, w.Review.CriadoEm },
                Conversa = w.Comments.OrderBy(c => c.CriadoEm).Select(c => new { Autor = c.Autor.Nome, c.Texto, c.CriadoEm, c.EditadoEm }).ToList(),
                Fotos = w.Photos.OrderBy(p => p.CriadoEm).Select(p => new { p.Id, p.ChaveArquivo, p.Largura, p.Altura, p.TamanhoBytes, p.CriadoEm }).ToList(),
            }).ToListAsync(ct);

        var provas = await db.AthleteGoals.AsNoTracking().Where(g => g.AthleteId == userId)
            .OrderBy(g => g.Data)
            .Select(g => new { g.Id, g.Tipo, g.Modalidade, g.Nome, g.Data, g.DistanciaM, g.TempoAlvoSeg, g.Local, g.Prioridade, g.Resultado, g.CriadoEm })
            .ToListAsync(ct);
        var alertas = await db.LoadAlerts.AsNoTracking().Where(a => a.AthleteId == userId)
            .OrderBy(a => a.CriadoEm)
            .Select(a => new { a.Tipo, a.Detalhe, a.CriadoEm, a.ResolvidoEm }).ToListAsync(ct);

        // Treinador: conteúdo de autoria própria. Dos atletas, só o nome (os dados de saúde são deles).
        var catalogo = await db.WorkoutTemplates.AsNoTracking().Where(t => t.CoachId == userId)
            .OrderBy(t => t.CriadoEm)
            .Select(t => new { t.Id, t.Modalidade, t.Nome, t.Tipo, t.Descricao, t.Estrutura, t.DistanciaEstimadaM, t.DuracaoEstimadaSeg, t.Tags, t.Arquivado, t.CriadoEm })
            .ToListAsync(ct);
        var planos = await db.TrainingPlans.AsNoTracking().Where(p => p.CoachId == userId)
            .OrderBy(p => p.CriadoEm)
            .Select(p => new
            {
                p.Id, p.Nome, p.Descricao, p.NumeroSemanas, p.Objetivo, p.Tags, p.Arquivado, p.CriadoEm,
                Itens = p.Itens.OrderBy(i => i.Semana).ThenBy(i => i.DiaSemana).ThenBy(i => i.Ordem)
                    .Select(i => new { i.Semana, i.DiaSemana, i.Ordem, i.Modalidade, i.Nome, i.Tipo, i.Descricao, i.Estrutura }).ToList(),
            }).ToListAsync(ct);
        var grupos = await db.AthleteGroups.AsNoTracking().Where(g => g.CoachId == userId)
            .Select(g => new { g.Id, g.Nome, g.Cor, g.Descricao, Atletas = g.Membros.Select(m => m.Athlete.Nome).ToList() })
            .ToListAsync(ct);
        var prescricoes = await db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.CoachId == userId && w.AthleteId != userId)
            .OrderBy(w => w.Data)
            .Select(w => new { w.Id, w.Data, Atleta = w.Athlete.Nome, w.Modalidade, w.Nome, w.Tipo, w.Descricao, w.Estrutura, w.NotaDoTreinador, w.Status })
            .ToListAsync(ct);
        var comentariosEscritos = await db.WorkoutComments.AsNoTracking()
            .Where(c => c.AutorId == userId && c.ScheduledWorkout.AthleteId != userId)
            .OrderBy(c => c.CriadoEm)
            .Select(c => new { c.ScheduledWorkoutId, c.Texto, c.CriadoEm, c.EditadoEm }).ToListAsync(ct);
        var avaliacoesFeitas = await db.CoachReviews.AsNoTracking()
            .Where(r => r.CoachId == userId)
            .Select(r => new { r.ScheduledWorkoutId, r.Nota, r.ComentarioAvaliacao, r.CriadoEm }).ToListAsync(ct);

        // Pedidos para ser treinador. Do admin que decidiu, nada (nem id nem nome).
        var solicitacoesTreinador = await db.SolicitacoesTreinador.AsNoTracking().Where(x => x.UserId == userId)
            .OrderBy(x => x.CriadoEm)
            .Select(x => new { x.Id, x.Bio, x.Cref, x.Modalidades, x.Especialidades, x.Mensagem, x.Status, x.CriadoEm, x.DecididoEm, x.MotivoRecusa })
            .ToListAsync(ct);

        var notificacoes = await db.Notifications.AsNoTracking().Where(n => n.UserId == userId)
            .OrderBy(n => n.CriadoEm)
            .Select(n => new { n.Tipo, n.Titulo, n.Mensagem, n.Url, n.CriadoEm, n.LidaEm }).ToListAsync(ct);
        var aparelhos = await db.PushSubscriptions.AsNoTracking().Where(s => s.UserId == userId)
            .Select(s => new { s.UserAgent, s.CriadoEm }).ToListAsync(ct);

        // Fotos: as dos treinos do próprio atleta + as que ele enviou + foto de perfil.
        var fotos = await db.WorkoutPhotos.AsNoTracking()
            .Where(p => p.ScheduledWorkout.AthleteId == userId || p.UploadedById == userId)
            .OrderBy(p => p.CriadoEm)
            .Select(p => new { p.Id, p.ChaveArquivo, p.ScheduledWorkout.Data }).ToListAsync(ct);
        var arquivos = fotos.Select(f => (f.ChaveArquivo, $"fotos/{f.Data:yyyy-MM-dd}_{f.Id:N}{Extensao(f.ChaveArquivo)}")).ToList();
        if (!string.IsNullOrEmpty(user.FotoPerfilKey))
            arquivos.Add((user.FotoPerfilKey, $"fotos/perfil{Extensao(user.FotoPerfilKey)}"));

        var dados = new
        {
            Exportacao = new
            {
                GeradoEm = DateTime.UtcNow,
                Aplicativo = "CN Endurance",
                Descricao = "Seus dados pessoais (LGPD, art. 18). Distâncias em metros, durações em segundos, paces em segundos por km.",
            },
            Conta = new
            {
                user.Id, user.Nome, user.Email, user.EmailConfirmed, user.Telefone, user.PhoneNumber, user.DataNascimento,
                user.UnidadeDistancia, user.Tema, user.CriadoEm, Papeis = roles,
                Consentimento = new { user.TermosAceitosVersao, user.ConsentimentoDadosSaudeEm },
            },
            PerfilAtleta = athleteProfile,
            Zonas = zonas,
            PerfilTreinador = coachProfile,
            SolicitacoesTreinador = solicitacoesTreinador,
            Vinculos = vinculos,
            Treinos = treinos,
            ProvasEObjetivos = provas,
            AlertasDeCarga = alertas,
            Treinador = new
            {
                Catalogo = catalogo,
                Planos = planos,
                Grupos = grupos,
                TreinosPrescritos = prescricoes,
                ComentariosEscritos = comentariosEscritos,
                AvaliacoesFeitas = avaliacoesFeitas,
            },
            Notificacoes = notificacoes,
            AparelhosComNotificacao = aparelhos,
        };
        return new Exportacao(dados, arquivos);
    }

    private static string Extensao(string key)
    {
        var ext = Path.GetExtension(key);
        return string.IsNullOrEmpty(ext) || ext.Length > 6 ? ".jpg" : ext.ToLowerInvariant();
    }

    // ------------------------------------------------------------------ Exclusão

    public async Task<ExclusaoResultado> DeleteAccountAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
        var nome = user.Nome;

        // Objetos no storage: fotos dos treinos do atleta, fotos que ele enviou e foto de perfil.
        var chaves = (await db.WorkoutPhotos
                .Where(p => p.ScheduledWorkout.AthleteId == userId || p.UploadedById == userId)
                .Select(p => new { p.ChaveArquivo, p.ChaveMiniatura })
                .ToListAsync(ct))
            .SelectMany(p => new[] { p.ChaveArquivo, p.ChaveMiniatura })
            .ToList();
        if (!string.IsNullOrEmpty(user.FotoPerfilKey)) chaves.Add(user.FotoPerfilKey);

        var agora = DateTime.UtcNow;
        var vinculosAtivos = await db.CoachingRelationships
            .Where(r => (r.AthleteId == userId || r.CoachId == userId) && (r.Status == CoachingStatus.Active || r.Status == CoachingStatus.Pending))
            .ToListAsync(ct);
        var avisar = vinculosAtivos.Where(r => r.Status == CoachingStatus.Active)
            .Select(r => r.AthleteId == userId ? r.CoachId : r.AthleteId).Distinct().ToList();

        bool anonimizar;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            foreach (var r in vinculosAtivos)
            {
                r.Status = r.Status == CoachingStatus.Pending ? CoachingStatus.Cancelled : CoachingStatus.Ended;
                r.EncerradoEm = agora;
            }
            await db.SaveChangesAsync(ct);

            // Dados próprios (a maior parte também cairia por cascade, mas apagamos explicitamente para o caso de anonimização).
            await db.Notifications.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await db.PushSubscriptions.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await db.WorkoutComments.Where(x => x.AutorId == userId).ExecuteDeleteAsync(ct);
            await db.WorkoutPhotos.Where(x => x.UploadedById == userId).ExecuteDeleteAsync(ct);
            await db.ScheduledWorkouts.Where(x => x.AthleteId == userId).ExecuteDeleteAsync(ct); // execução, fotos, conversa, avaliação: cascade
            await db.AthleteGoals.Where(x => x.AthleteId == userId).ExecuteDeleteAsync(ct);
            await db.AthleteZones.Where(x => x.AthleteId == userId).ExecuteDeleteAsync(ct);
            await db.LoadAlerts.Where(x => x.AthleteId == userId || x.CoachId == userId).ExecuteDeleteAsync(ct);
            await db.AthleteGroupMembers.Where(x => x.AthleteId == userId).ExecuteDeleteAsync(ct);
            await db.AthleteGroups.Where(x => x.CoachId == userId).ExecuteDeleteAsync(ct);
            await db.PlanAssignments.Where(x => x.AthleteId == userId).ExecuteDeleteAsync(ct);
            await db.AthleteProfiles.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await db.CoachProfiles.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            // Pedidos para ser treinador: os dele somem; nos que ele decidiu como admin, a decisão fica sem autor.
            await db.SolicitacoesTreinador.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);
            await db.SolicitacoesTreinador.Where(x => x.DecididoPorId == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.DecididoPorId, (Guid?)null), ct);
            await db.AthleteZones.Where(x => x.AtualizadoPorId == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(z => z.AtualizadoPorId, (Guid?)null), ct);

            // Conteúdo do treinador que outros usam (treinos prescritos guardam snapshot e só referenciam o modelo).
            await db.AssignmentBatches.Where(x => x.CoachId == userId).ExecuteDeleteAsync(ct);
            await db.WorkoutTemplates.Where(x => x.CoachId == userId).ExecuteDeleteAsync(ct);
            // Planos: as aplicações (PlanAssignment) caem junto; os treinos dos atletas ficam (PlanAssignmentId → null).
            await db.TrainingPlans.Where(x => x.CoachId == userId).ExecuteDeleteAsync(ct);

            // Registros de terceiros que apontam para este usuário (FK Restrict) → anonimiza em vez de apagar.
            anonimizar = await db.ScheduledWorkouts.AnyAsync(w => w.CoachId == userId, ct)
                || await db.CoachReviews.AnyAsync(r => r.CoachId == userId, ct)
                || await db.AthleteGoals.AnyAsync(g => g.CriadoPorId == userId, ct)
                || await db.PlanAssignments.AnyAsync(a => a.CoachId == userId, ct);

            if (anonimizar)
            {
                await AnonimizarAsync(user, ct);
            }
            else
            {
                var r = await users.DeleteAsync(user);
                if (!r.Succeeded) throw new InvalidOperationException("Falha ao excluir usuário: " + string.Join("; ", r.Errors.Select(e => e.Code)));
            }
            await tx.CommitAsync(ct);
        }

        // Storage depois do commit: se falhar, os dados já não existem e sobra só objeto órfão (logado).
        var apagados = 0;
        foreach (var key in chaves.Where(k => !string.IsNullOrEmpty(k)).Distinct())
        {
            try { await storage.DeleteAsync(key, ct); apagados++; }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Falha ao apagar objeto {Key} na exclusão da conta {UserId}", key, userId);
            }
        }
        await TryDeletePrefixAsync($"users/{userId:N}/", userId, ct);
        // Fotos de treino gravadas pelo Feedback (fotos/{atleta}/{treino}/…, inclusive miniaturas): as chaves acima já
        // cobrem as linhas WorkoutPhoto; o prefixo garante que nada órfão (ex.: upload sem linha no banco) sobre.
        await TryDeletePrefixAsync(Feedback.PhotoService.Prefixo(userId), userId, ct);
        await TryDeletePrefixAsync($"users/{userId}/", userId, ct);

        // Avisa as outras partes dos vínculos ativos (depois do commit; melhor esforço).
        try
        {
            await notifications.NotifyManyAsync(avisar, NotificationTypes.VinculoEncerrado, "Vínculo encerrado",
                $"{nome} encerrou a conta no CN Endurance.", null, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Falha ao avisar vínculos da exclusão da conta {UserId}", userId);
        }

        logger.LogInformation("Conta {UserId} excluída (anonimizada: {Anonimizada}, objetos: {Objetos})", userId, anonimizar, apagados);
        return new ExclusaoResultado(anonimizar, apagados);
    }

    private async Task TryDeletePrefixAsync(string prefix, Guid userId, CancellationToken ct)
    {
        try { await storage.DeletePrefixAsync(prefix, ct); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Falha ao apagar prefixo {Prefix} na exclusão da conta {UserId}", prefix, userId);
        }
    }

    private async Task AnonimizarAsync(ApplicationUser user, CancellationToken ct)
    {
        var email = $"excluido-{user.Id:N}@{EmailAnonimoDominio}";
        user.Nome = "Conta excluída";
        user.UserName = email;
        user.NormalizedUserName = email.ToUpperInvariant();
        user.Email = email;
        user.NormalizedEmail = email.ToUpperInvariant();
        user.EmailConfirmed = false;
        user.PasswordHash = null;
        user.PhoneNumber = null;
        user.PhoneNumberConfirmed = false;
        user.Telefone = null;
        user.FotoPerfilKey = null;
        user.DataNascimento = null;
        user.ConsentimentoDadosSaudeEm = null;
        user.TwoFactorEnabled = false;
        user.LockoutEnabled = true;
        user.LockoutEnd = DateTimeOffset.MaxValue;
        user.SecurityStamp = Guid.NewGuid().ToString("N"); // invalida cookies em outros aparelhos
        user.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync(ct);

        await db.UserRoles.Where(x => x.UserId == user.Id).ExecuteDeleteAsync(ct);
        await db.UserClaims.Where(x => x.UserId == user.Id).ExecuteDeleteAsync(ct);
        await db.UserLogins.Where(x => x.UserId == user.Id).ExecuteDeleteAsync(ct);
        await db.UserTokens.Where(x => x.UserId == user.Id).ExecuteDeleteAsync(ct);
    }
}
