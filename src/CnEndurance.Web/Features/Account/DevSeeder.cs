using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Account;

/// <summary>
/// Usuários de teste para desenvolvimento local (README, "Usuários de teste"): um treinador e um atleta, com e-mail
/// confirmado e vínculo ativo entre os dois. Idempotente: cria só o que falta e nunca altera senha nem dados de quem já existe.
/// </summary>
public sealed class DevSeeder(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    TimeProvider clock,
    ILogger<DevSeeder> logger)
{
    public const string TreinadorEmail = "treinador@teste.local";
    public const string AtletaEmail = "atleta@teste.local";
    public const string Senha = "Teste@12345";

    public async Task SemearAsync(CancellationToken ct = default)
    {
        var treinador = await GarantirUsuarioAsync(TreinadorEmail, "Treinador Teste", Roles.Coach, ct);
        var atleta = await GarantirUsuarioAsync(AtletaEmail, "Atleta Teste", Roles.Athlete, ct);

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
                MensagemSolicitacao = "Vínculo de teste",
                SolicitadoEm = agora,
                RespondidoEm = agora,
            });
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Seed de desenvolvimento: vínculo {Treinador} → {Atleta} criado", TreinadorEmail, AtletaEmail);
        }
    }

    private async Task<ApplicationUser> GarantirUsuarioAsync(string email, string nome, string papel, CancellationToken ct)
    {
        var existente = await userManager.FindByEmailAsync(email);
        if (existente is not null) return existente;

        var agora = clock.GetUtcNow().UtcDateTime;
        var atleta = papel == Roles.Athlete;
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
        await userManager.AddToRoleAsync(user, papel);
        if (atleta) db.AthleteProfiles.Add(new AthleteProfile { UserId = user.Id });
        else db.CoachProfiles.Add(new CoachProfile { UserId = user.Id, CodigoConvite = CodigoConvite.Gerar() });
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
