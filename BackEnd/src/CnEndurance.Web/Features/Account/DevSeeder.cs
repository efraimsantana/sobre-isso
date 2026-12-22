using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Account;

/// <summary>
/// Usuários de teste para desenvolvimento local (README, "Usuários de teste"): um treinador e um atleta, com e-mail
/// confirmado e vínculo ativo entre os dois; um admin (Admin + Athlete) e um atleta candidato com uma solicitação de
/// treinador pendente; e um treinador de fortalecimento (modalidade Fortalecimento) também vinculado ao atleta, para o
/// cenário "treinador de corrida + treinador de força". Idempotente: cria só o que falta e nunca altera senha nem dados de quem já existe.
/// </summary>
public sealed class DevSeeder(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    TimeProvider clock,
    ILogger<DevSeeder> logger)
{
    public const string TreinadorEmail = "treinador@teste.local";
    public const string AtletaEmail = "atleta@teste.local";
    public const string AdminEmail = "admin@teste.local";
    public const string CandidatoEmail = "candidato@teste.local";
    public const string TreinadorForcaEmail = "forca@teste.local";
    public const string Senha = "Teste@12345";

    public async Task SemearAsync(CancellationToken ct = default)
    {
        var treinador = await GarantirUsuarioAsync(TreinadorEmail, "Treinador Teste", [Roles.Coach], ct,
            [Modalidade.Corrida, Modalidade.Ciclismo]);
        var atleta = await GarantirUsuarioAsync(AtletaEmail, "Atleta Teste", [Roles.Athlete], ct);
        // Admin direto no seed: o AdminBootstrapper roda antes, quando a conta ainda não existe.
        await GarantirUsuarioAsync(AdminEmail, "Admin Teste", [Roles.Admin, Roles.Athlete], ct);
        var candidato = await GarantirUsuarioAsync(CandidatoEmail, "Candidato Teste", [Roles.Athlete], ct);
        var treinadorForca = await GarantirUsuarioAsync(TreinadorForcaEmail, "Treinadora Força Teste", [Roles.Coach], ct,
            [Modalidade.Fortalecimento]);
        await GarantirVinculoAsync(treinadorForca, atleta, [Modalidade.Fortalecimento], "Fortalecimento", ct);

        var vinculado = await db.CoachingRelationships.AnyAsync(r =>
            r.CoachId == treinador.Id && r.AthleteId == atleta.Id
            && (r.Status == CoachingStatus.Active || r.Status == CoachingStatus.Pending), ct);
        if (!vinculado)
        {
            var agora = clock.GetUtcNow().UtcDateTime;
            db.CoachingRelationships.Add(new CoachingRelationship
            {
                CoachId = treinador.Id,
                AthleteId = atleta.Id,
                Status = CoachingStatus.Active,
                Origem = CoachingOrigem.Convite,
                Foco = "Corrida",
                Modalidades = [Modalidade.Corrida, Modalidade.Ciclismo],
                MensagemSolicitacao = "Vínculo de teste",
                SolicitadoEm = agora,
                RespondidoEm = agora,
            });
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seed de desenvolvimento: vínculo {Treinador} → {Atleta} criado", TreinadorEmail, AtletaEmail);
        }

        // Bancos de dev criados antes do ciclismo: acrescenta a modalidade ao vínculo existente.
        var vinculoAtivo = await db.CoachingRelationships.FirstOrDefaultAsync(r =>
            r.CoachId == treinador.Id && r.AthleteId == atleta.Id && r.Status == CoachingStatus.Active, ct);
        if (vinculoAtivo is not null && !vinculoAtivo.Modalidades.Contains(Modalidade.Ciclismo))
        {
            vinculoAtivo.Modalidades = [.. vinculoAtivo.Modalidades, Modalidade.Ciclismo];
            await db.SaveChangesAsync(ct);
        }

        // Zonas de ciclismo do atleta (docs/PLANO-CICLISMO.md §7): FTP 250 W e FC de limiar 165.
        if (!await db.AthleteZones.AnyAsync(z => z.AthleteId == atleta.Id && z.Modalidade == Modalidade.Ciclismo, ct))
        {
            db.AthleteZones.Add(new AthleteZones
            {
                AthleteId = atleta.Id,
                Modalidade = Modalidade.Ciclismo,
                FtpWatts = 250,
                FcLimiar = 165,
                MetodoFc = MetodoFc.Limiar,
                AtualizadoEm = clock.GetUtcNow().UtcDateTime,
                AtualizadoPorId = treinador.Id,
            });
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seed de desenvolvimento: zonas de ciclismo de {Atleta} criadas", AtletaEmail);
        }

        // Exemplo para a fila do admin. Qualquer solicitação já existente (mesmo decidida ou cancelada) conta: não recria.
        if (!await db.SolicitacoesTreinador.AnyAsync(s => s.UserId == candidato.Id, ct))
        {
            db.SolicitacoesTreinador.Add(new SolicitacaoTreinador
            {
                UserId = candidato.Id,
                Bio = "Corredor há 10 anos, treino um grupo de corrida no parque aos fins de semana.",
                Cref = "000000-G/SP",
                Modalidades = [Modalidade.Corrida],
                Especialidades = "5 km, 10 km, meia maratona",
                Mensagem = "Quero acompanhar meu grupo pelo app.",
                Status = StatusSolicitacaoTreinador.Pendente,
                CriadoEm = clock.GetUtcNow().UtcDateTime,
            });
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seed de desenvolvimento: solicitação de treinador de {Candidato} criada", CandidatoEmail);
        }
    }

    private async Task GarantirVinculoAsync(ApplicationUser treinador, ApplicationUser atleta, List<Modalidade> modalidades, string foco, CancellationToken ct)
    {
        var vinculado = await db.CoachingRelationships.AnyAsync(r =>
            r.CoachId == treinador.Id && r.AthleteId == atleta.Id
            && (r.Status == CoachingStatus.Active || r.Status == CoachingStatus.Pending), ct);
        if (vinculado) return;
        var agora = clock.GetUtcNow().UtcDateTime;
        db.CoachingRelationships.Add(new CoachingRelationship
        {
            CoachId = treinador.Id,
            AthleteId = atleta.Id,
            Status = CoachingStatus.Active,
            Origem = CoachingOrigem.Convite,
            Modalidades = modalidades,
            Foco = foco,
            MensagemSolicitacao = "Vínculo de teste",
            SolicitadoEm = agora,
            RespondidoEm = agora,
        });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seed de desenvolvimento: vínculo {Treinador} → {Atleta} criado", treinador.Email, atleta.Email);
    }

    private async Task<ApplicationUser> GarantirUsuarioAsync(string email, string nome, string[] papeis, CancellationToken ct,
        List<Modalidade>? modalidadesTreinador = null)
    {
        var existente = await userManager.FindByEmailAsync(email);
        if (existente is not null) return existente;

        var agora = clock.GetUtcNow().UtcDateTime;
        var atleta = papeis.Contains(Roles.Athlete);
        var treinador = papeis.Contains(Roles.Coach);
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Nome = nome,
            TermosAceitosVersao = AccountConstants.TermosVersaoAtual,
            ConsentimentoDadosSaudeEm = atleta ? agora : null,
            CriadoEm = agora,
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var result = await userManager.CreateAsync(user, Senha);
        if (!result.Succeeded)
            throw new InvalidOperationException($"Seed de desenvolvimento: não foi possível criar {email}: "
                + string.Join("; ", result.Errors.Select(e => e.Description)));
        await userManager.AddToRolesAsync(user, papeis);
        if (atleta) db.AthleteProfiles.Add(new AthleteProfile { UserId = user.Id });
        if (treinador)
        {
            var perfil = new CoachProfile { UserId = user.Id, CodigoConvite = CodigoConvite.Gerar() };
            if (modalidadesTreinador is not null) perfil.Modalidades = modalidadesTreinador;
            db.CoachProfiles.Add(perfil);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        logger.LogInformation("Seed de desenvolvimento: {Email} criado", email);
        return user;
    }
}

/// <summary>Roda o <see cref="DevSeeder"/> na subida, só no ambiente Development (desligue com DevSeed:Enabled=false).</summary>
public sealed class DevSeedHostedService(
    IServiceScopeFactory scopes,
    IHostEnvironment env,
    IConfiguration config,
    ILogger<DevSeedHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (!env.IsDevelopment() || !config.GetValue("DevSeed:Enabled", true)) return;
        try
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<DevSeeder>().SemearAsync(ct);
        }
        catch (Exception e)
        {
            // Banco fora do ar ou sem migrations: o app sobe mesmo assim.
            logger.LogWarning(e, "Seed de desenvolvimento não rodou. Rode `dotnet ef database update` e reinicie.");
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
