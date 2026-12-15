using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Account;

/// <summary>
/// Avisos da solicitação de treinador (docs/PLANO-APROVACAO-TREINADOR.md §7): notificação in-app/push
/// (<see cref="INotificationService"/>) e, na aprovação e na recusa, também e-mail ao solicitante.
/// Chamado pelo <see cref="SolicitacaoTreinadorService"/> DEPOIS do SaveChanges/commit da operação.
/// Falhas de envio são registradas e nunca desfazem a operação.
/// </summary>
public interface ISolicitacaoTreinadorNotifier
{
    /// <summary>Nova solicitação → todos os usuários com papel Admin.</summary>
    Task SolicitacaoCriadaAsync(SolicitacaoTreinador solicitacao, CancellationToken ct = default);

    /// <summary>Aprovada → solicitante (in-app/push + e-mail).</summary>
    Task AprovadaAsync(SolicitacaoTreinador solicitacao, CancellationToken ct = default);

    /// <summary>Recusada → solicitante (in-app/push + e-mail com o motivo).</summary>
    Task RecusadaAsync(SolicitacaoTreinador solicitacao, CancellationToken ct = default);
}

public sealed class SolicitacaoTreinadorNotifier(
    AppDbContext db,
    IEmailSender emailSender,
    INotificationService notifications,
    IHttpContextAccessor http,
    ILogger<SolicitacaoTreinadorNotifier> logger) : ISolicitacaoTreinadorNotifier
{
    public const string UrlAdmin = "/admin/treinadores";
    public const string UrlAprovado = "/perfil?handler=AtualizarPapeis";
    public const string UrlRecusado = "/perfil#treinador";

    public async Task SolicitacaoCriadaAsync(SolicitacaoTreinador solicitacao, CancellationToken ct = default)
    {
        await TentarAsync(async () =>
        {
            var nome = await db.Users.AsNoTracking().Where(u => u.Id == solicitacao.UserId).Select(u => u.Nome).FirstOrDefaultAsync(ct) ?? "";
            var adminRoleId = db.Roles.Where(r => r.NormalizedName == Roles.Admin.ToUpperInvariant()).Select(r => r.Id);
            var admins = await db.UserRoles.AsNoTracking()
                .Where(ur => adminRoleId.Contains(ur.RoleId))
                .Select(ur => ur.UserId)
                .ToListAsync(ct);
            await notifications.NotifyManyAsync(admins, NotificationTypes.SolicitacaoTreinador,
                "Nova solicitação de treinador", $"Nova solicitação de treinador: {nome}.", UrlAdmin, ct);
        }, solicitacao);
    }

    public async Task AprovadaAsync(SolicitacaoTreinador solicitacao, CancellationToken ct = default)
    {
        const string titulo = "Seu perfil de treinador foi aprovado";
        const string texto = "Agora você pode convidar atletas e prescrever treinos. Toque para ativar o modo Treinador.";
        await TentarAsync(() => notifications.NotifyAsync(solicitacao.UserId, NotificationTypes.TreinadorAprovado,
            titulo, texto, UrlAprovado, ct), solicitacao);

        await EmailAsync(solicitacao, "Seu perfil de treinador foi aprovado — CN Endurance",
            "Sua solicitação para ser treinador no CN Endurance foi aprovada. Agora você pode convidar atletas e prescrever treinos.",
            "Ativar modo Treinador", UrlAprovado, ct);
    }

    public async Task RecusadaAsync(SolicitacaoTreinador solicitacao, CancellationToken ct = default)
    {
        var motivo = solicitacao.MotivoRecusa ?? "";
        await TentarAsync(() => notifications.NotifyAsync(solicitacao.UserId, NotificationTypes.TreinadorRecusado,
            "Sua solicitação de treinador não foi aprovada", $"Motivo: {motivo}", UrlRecusado, ct), solicitacao);

        await EmailAsync(solicitacao, "Sua solicitação de treinador não foi aprovada — CN Endurance",
            $"Sua solicitação para ser treinador no CN Endurance não foi aprovada. Motivo: {motivo} Você pode enviar uma nova solicitação pelo seu perfil quando quiser.",
            "Abrir meu perfil", UrlRecusado, ct);
    }

    private async Task EmailAsync(SolicitacaoTreinador solicitacao, string assunto, string texto, string rotulo, string caminho, CancellationToken ct)
    {
        await TentarAsync(async () =>
        {
            var user = await db.Users.AsNoTracking().Where(u => u.Id == solicitacao.UserId)
                .Select(u => new { u.Nome, u.Email }).FirstOrDefaultAsync(ct);
            if (string.IsNullOrEmpty(user?.Email)) return;
            await emailSender.SendEmailAsync(user.Email, assunto,
                EmailTemplates.Botao($"Olá, {user.Nome}!", texto, rotulo, LinkAbsoluto(caminho)));
        }, solicitacao);
    }

    private string LinkAbsoluto(string caminho) =>
        http.HttpContext?.Request is { } req ? $"{req.Scheme}://{req.Host}{req.PathBase}{caminho}" : caminho;

    private async Task TentarAsync(Func<Task> acao, SolicitacaoTreinador solicitacao)
    {
        try { await acao(); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Falha ao avisar sobre a solicitação de treinador {SolicitacaoId}", solicitacao.Id);
        }
    }
}
