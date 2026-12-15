using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Coaching;

/// <summary>
/// Avisos dos eventos do vínculo: notificação in-app/push (<see cref="INotificationService"/>) e, para a
/// solicitação recebida, também e-mail ao treinador. Chamado pelo <see cref="VinculoService"/> DEPOIS do
/// SaveChanges da operação. Falhas de envio são registradas e nunca desfazem a operação.
/// </summary>
public interface ICoachingNotifier
{
    /// <summary>Atleta pediu vínculo (busca ou convite) → treinador (in-app/push + e-mail).</summary>
    Task SolicitacaoRecebidaAsync(CoachingRelationship rel, CancellationToken ct = default);

    /// <summary>Treinador aceitou → atleta (VinculoAceito). Recusa não gera aviso.</summary>
    Task SolicitacaoRespondidaAsync(CoachingRelationship rel, CancellationToken ct = default);

    /// <summary>Vínculo encerrado por um dos lados → o outro lado (VinculoEncerrado).</summary>
    Task VinculoEncerradoAsync(CoachingRelationship rel, Guid encerradoPorId, CancellationToken ct = default);
}

public sealed class CoachingNotifier(
    AppDbContext db,
    IEmailSender emailSender,
    INotificationService notifications,
    IHttpContextAccessor http,
    LinkGenerator links,
    ILogger<CoachingNotifier> logger) : ICoachingNotifier
{
    public async Task SolicitacaoRecebidaAsync(CoachingRelationship rel, CancellationToken ct = default)
    {
        var (coach, atleta) = await PartesAsync(rel, ct);
        var texto = $"{atleta.Nome} quer treinar com você" + (rel.Foco is null ? "." : $" (foco: {rel.Foco}).");

        await TentarAsync(() => notifications.NotifyAsync(rel.CoachId, NotificationTypes.SolicitacaoVinculo,
            "Nova solicitação de atleta", texto, AppRoutes.Atletas, ct), rel);

        await TentarAsync(async () =>
        {
            if (string.IsNullOrEmpty(coach.Email)) return;
            var ctx = http.HttpContext;
            var link = ctx is null ? AppRoutes.Atletas : links.GetUriByPage(ctx, "/Coaching/Athletes") ?? AppRoutes.Atletas;
            var corpo = texto + (rel.MensagemSolicitacao is null ? "" : $" Mensagem: “{rel.MensagemSolicitacao}”");
            await emailSender.SendEmailAsync(coach.Email, "Nova solicitação de atleta — CN Endurance",
                EmailTemplates.Botao($"Olá, {coach.Nome}!", corpo, "Ver solicitação", link));
        }, rel);
    }

    public async Task SolicitacaoRespondidaAsync(CoachingRelationship rel, CancellationToken ct = default)
    {
        if (rel.Status != CoachingStatus.Active) return; // recusa: sem aviso (decisão de produto: evitar constrangimento)
        var (coach, _) = await PartesAsync(rel, ct);
        await TentarAsync(() => notifications.NotifyAsync(rel.AthleteId, NotificationTypes.VinculoAceito,
            "Solicitação aceita!", $"{coach.Nome} aceitou treinar com você. Bora!", "/treinadores", ct), rel);
    }

    public async Task VinculoEncerradoAsync(CoachingRelationship rel, Guid encerradoPorId, CancellationToken ct = default)
    {
        var (coach, atleta) = await PartesAsync(rel, ct);
        var (destino, quem, url) = encerradoPorId == rel.CoachId
            ? (rel.AthleteId, coach.Nome, "/treinadores")
            : (rel.CoachId, atleta.Nome, AppRoutes.Atletas);
        await TentarAsync(() => notifications.NotifyAsync(destino, NotificationTypes.VinculoEncerrado,
            "Vínculo encerrado", $"{quem} encerrou o vínculo de treino.", url, ct), rel);
    }

    private sealed record Parte(string Nome, string? Email);

    private async Task<(Parte Coach, Parte Atleta)> PartesAsync(CoachingRelationship rel, CancellationToken ct)
    {
        var us = await db.Users.AsNoTracking().Where(u => u.Id == rel.CoachId || u.Id == rel.AthleteId)
            .Select(u => new { u.Id, u.Nome, u.Email }).ToListAsync(ct);
        Parte P(Guid id) => us.FirstOrDefault(u => u.Id == id) is { } u ? new Parte(u.Nome, u.Email) : new Parte("", null);
        return (P(rel.CoachId), P(rel.AthleteId));
    }

    private async Task TentarAsync(Func<Task> acao, CoachingRelationship rel)
    {
        try { await acao(); }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Falha ao avisar sobre o vínculo {RelId}", rel.Id);
        }
    }
}
