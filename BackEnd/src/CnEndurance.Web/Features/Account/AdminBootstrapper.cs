using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Features.Account;

/// <summary>Configuração "Admin": e-mails que recebem o papel Admin (env: Admin__Emails__0, Admin__Emails__1…).</summary>
public sealed class AdminOptions
{
    public const string Section = "Admin";
    public List<string> Emails { get; set; } = [];

    public bool EhAdmin(string? email) =>
        !string.IsNullOrWhiteSpace(email) && Emails.Any(e => string.Equals(e.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Concede o papel Admin às contas da configuração Admin:Emails que já confirmaram o e-mail.
/// Só adiciona: tirar um e-mail da configuração não remove o papel (remova pelo banco).
/// </summary>
public sealed class AdminBootstrapper(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    IOptions<AdminOptions> options,
    ILogger<AdminBootstrapper> logger)
{
    /// <summary>Roda para todos os e-mails configurados. Retorna quantas contas ganharam o papel.</summary>
    public async Task<int> GarantirTodosAsync(CancellationToken ct = default)
    {
        var normalizados = options.Value.Emails
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => users.NormalizeEmail(e.Trim()))
            .Distinct()
            .ToList();
        if (normalizados.Count == 0) return 0;

        var contas = await db.Users.Where(u => normalizados.Contains(u.NormalizedEmail!)).ToListAsync(ct);
        var concedidos = 0;
        foreach (var user in contas)
            if (await GarantirAsync(user)) concedidos++;
        return concedidos;
    }

    /// <summary>Dá o papel Admin se o e-mail estiver na configuração e confirmado. Use após confirmar e-mail / login.</summary>
    public async Task<bool> GarantirAsync(ApplicationUser user)
    {
        if (!user.EmailConfirmed || !options.Value.EhAdmin(user.Email)) return false;
        if (await users.IsInRoleAsync(user, Roles.Admin)) return false;
        var r = await users.AddToRoleAsync(user, Roles.Admin);
        if (!r.Succeeded)
        {
            logger.LogError("Falha ao conceder Admin a {UserId}: {Erros}", user.Id, string.Join("; ", r.Errors.Select(e => e.Code)));
            return false;
        }
        logger.LogInformation("Papel Admin concedido a {UserId} (configuração Admin:Emails)", user.Id);
        return true;
    }
}

/// <summary>Aplica o <see cref="AdminBootstrapper"/> no startup. Banco fora do ar ou sem migrations: o app sobe mesmo assim.</summary>
public sealed class AdminBootstrapHostedService(
    IServiceScopeFactory scopes,
    IOptions<AdminOptions> options,
    ILogger<AdminBootstrapHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (options.Value.Emails.Count == 0) return;
        try
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<AdminBootstrapper>().GarantirTodosAsync(ct);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Não foi possível conceder o papel Admin no startup.");
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
