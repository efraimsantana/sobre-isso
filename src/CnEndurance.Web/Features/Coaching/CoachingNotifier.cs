using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Coaching;

/// <summary>
/// PONTO DE INTEGRAÇÃO com a feature Notifications (Fase 5): eventos do vínculo que geram aviso.
/// Hoje só a solicitação recebida manda e-mail ao treinador. A notificação in-app/push deve ser
/// acrescentada aqui (ex.: criar <c>Notification</c> + push) — as páginas e o <see cref="VinculoService"/>
/// já chamam estes métodos depois de gravar. Falhas de envio não desfazem a operação.
/// </summary>
public interface ICoachingNotifier
{
    /// <summary>Atleta pediu vínculo (busca ou convite) → avisar o treinador.</summary>
    Task SolicitacaoRecebidaAsync(CoachingRelationship rel, CancellationToken ct = default);

    /// <summary>Treinador aceitou/recusou → avisar o atleta. (Fase 5: in-app/push.)</summary>
    Task SolicitacaoRespondidaAsync(CoachingRelationship rel, CancellationToken ct = default);

    /// <summary>Vínculo encerrado por um dos lados → avisar o outro. (Fase 5: in-app/push.)</summary>
    Task VinculoEncerradoAsync(CoachingRelationship rel, Guid encerradoPorId, CancellationToken ct = default);
}

public sealed class CoachingNotifier(
    AppDbContext db,
    IEmailSender emailSender,
    IHttpContextAccessor http,
    LinkGenerator links,
    ILogger<CoachingNotifier> logger) : ICoachingNotifier
{
    public async Task SolicitacaoRecebidaAsync(CoachingRelationship rel, CancellationToken ct = default)
    {
        try
        {
            var nomes = await db.Users.Where(u => u.Id == rel.CoachId || u.Id == rel.AthleteId)
                .Select(u => new { u.Id, u.Nome, u.Email }).ToListAsync(ct);
            var coach = nomes.Single(u => u.Id == rel.CoachId);
            var atleta = nomes.Single(u => u.Id == rel.AthleteId);
            if (string.IsNullOrEmpty(coach.Email)) return;

            var ctx = http.HttpContext;
            var link = ctx is null ? AppRoutes.Atletas : links.GetUriByPage(ctx, "/Coaching/Athletes") ?? AppRoutes.Atletas;
            var texto = $"{atleta.Nome} quer treinar com você" + (rel.Foco is null ? "." : $" (foco: {rel.Foco}).");
            if (rel.MensagemSolicitacao is not null) texto += $" Mensagem: “{rel.MensagemSolicitacao}”";

            await emailSender.SendEmailAsync(coach.Email, "Nova solicitação de atleta — CN Endurance",
                EmailTemplates.Botao($"Olá, {coach.Nome}!", texto, "Ver solicitação", link));
        }
        catch (Exception e)
        {
            logger.LogError(e, "Falha ao avisar o treinador {CoachId} sobre a solicitação {RelId}", rel.CoachId, rel.Id);
        }
    }

    // Fase 5 (Notifications): notificação in-app/push para o atleta.
    public Task SolicitacaoRespondidaAsync(CoachingRelationship rel, CancellationToken ct = default) => Task.CompletedTask;

    // Fase 5 (Notifications): notificação in-app/push para o outro lado.
    public Task VinculoEncerradoAsync(CoachingRelationship rel, Guid encerradoPorId, CancellationToken ct = default) => Task.CompletedTask;
}
