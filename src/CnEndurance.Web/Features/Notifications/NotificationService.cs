using System.Text.Json;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Notifications;

/// <summary>
/// API de notificações usada pelas outras features. Grava a <see cref="Notification"/> (central in-app)
/// e dispara Web Push para todos os aparelhos inscritos do usuário. Falha de push nunca derruba quem chamou.
/// </summary>
public interface INotificationService
{
    /// <summary>
    /// Notifica um usuário. Chame DEPOIS do <c>SaveChangesAsync</c> da sua operação: este método salva o
    /// mesmo <see cref="AppDbContext"/> (escopo da requisição). <paramref name="tipo"/>: <see cref="NotificationTypes"/>.
    /// <paramref name="url"/>: caminho local para abrir ao tocar (ex.: "/treinos/{id}").
    /// </summary>
    Task<Notification> NotifyAsync(Guid userId, string tipo, string titulo, string mensagem, string? url = null, CancellationToken ct = default);

    /// <summary>Mesmo que <see cref="NotifyAsync"/> para vários destinatários (ex.: alerta para todos os treinadores ativos).</summary>
    Task NotifyManyAsync(IEnumerable<Guid> userIds, string tipo, string titulo, string mensagem, string? url = null, CancellationToken ct = default);

    Task<int> CountUnreadAsync(Guid userId, CancellationToken ct = default);
    Task<List<Notification>> ListAsync(Guid userId, int max = 50, CancellationToken ct = default);
    /// <summary>Marca como lida — só se for do usuário. Retorna null se não existir/não for dele.</summary>
    Task<Notification?> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct = default);
    Task<int> MarkAllReadAsync(Guid userId, CancellationToken ct = default);

    Task SaveSubscriptionAsync(Guid userId, string endpoint, string p256dh, string auth, string? userAgent, CancellationToken ct = default);
    Task RemoveSubscriptionAsync(Guid userId, string endpoint, CancellationToken ct = default);
}

public sealed class NotificationService(AppDbContext db, IPushSender push, ILogger<NotificationService> logger) : INotificationService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Notification> NotifyAsync(Guid userId, string tipo, string titulo, string mensagem, string? url = null, CancellationToken ct = default)
    {
        var n = Criar(userId, tipo, titulo, mensagem, url);
        db.Notifications.Add(n);
        await db.SaveChangesAsync(ct);
        await PushAsync([n], ct);
        return n;
    }

    public async Task NotifyManyAsync(IEnumerable<Guid> userIds, string tipo, string titulo, string mensagem, string? url = null, CancellationToken ct = default)
    {
        var lista = userIds.Distinct().Select(id => Criar(id, tipo, titulo, mensagem, url)).ToList();
        if (lista.Count == 0) return;
        db.Notifications.AddRange(lista);
        await db.SaveChangesAsync(ct);
        await PushAsync(lista, ct);
    }

    private static Notification Criar(Guid userId, string tipo, string titulo, string mensagem, string? url) => new()
    {
        UserId = userId,
        Tipo = Limitar(tipo, 60),
        Titulo = Limitar(titulo, 150),
        Mensagem = Limitar(mensagem, 1000),
        Url = url is null ? null : Limitar(url, 500),
    };

    private static string Limitar(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    private async Task PushAsync(IReadOnlyList<Notification> notificacoes, CancellationToken ct)
    {
        if (!push.Habilitado) return;
        try
        {
            var userIds = notificacoes.Select(n => n.UserId).ToList();
            var inscricoes = await db.PushSubscriptions.Where(s => userIds.Contains(s.UserId)).ToListAsync(ct);
            if (inscricoes.Count == 0) return;

            var expiradas = new List<PushSubscription>();
            foreach (var n in notificacoes)
            {
                var payload = JsonSerializer.Serialize(new
                {
                    title = n.Titulo,
                    body = n.Mensagem,
                    url = n.Url ?? "/notificacoes",
                    tag = n.Id.ToString(),
                    tipo = n.Tipo,
                }, Json);
                foreach (var sub in inscricoes.Where(s => s.UserId == n.UserId))
                {
                    if (await push.SendAsync(sub, payload, ct) == PushResultado.Expirado) expiradas.Add(sub);
                }
            }

            if (expiradas.Count > 0)
            {
                db.PushSubscriptions.RemoveRange(expiradas.Distinct());
                await db.SaveChangesAsync(ct);
                logger.LogInformation("{Quantidade} inscrição(ões) de push expirada(s) removida(s)", expiradas.Count);
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // A notificação in-app já foi gravada; push é melhor esforço.
            logger.LogWarning(e, "Falha ao disparar Web Push");
        }
    }

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken ct = default) =>
        db.Notifications.CountAsync(n => n.UserId == userId && n.LidaEm == null, ct);

    public Task<List<Notification>> ListAsync(Guid userId, int max = 50, CancellationToken ct = default) =>
        db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CriadoEm)
            .Take(max)
            .ToListAsync(ct);

    public async Task<Notification?> MarkReadAsync(Guid userId, Guid notificationId, CancellationToken ct = default)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == notificationId && x.UserId == userId, ct);
        if (n is null) return null;
        if (n.LidaEm is null)
        {
            n.LidaEm = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        return n;
    }

    public Task<int> MarkAllReadAsync(Guid userId, CancellationToken ct = default) =>
        db.Notifications
            .Where(n => n.UserId == userId && n.LidaEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.LidaEm, DateTime.UtcNow), ct);

    public async Task SaveSubscriptionAsync(Guid userId, string endpoint, string p256dh, string auth, string? userAgent, CancellationToken ct = default)
    {
        // O endpoint é único: o mesmo navegador pode trocar de conta → a inscrição passa a ser do usuário atual.
        var sub = await db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == endpoint, ct);
        if (sub is null)
        {
            sub = new PushSubscription { Endpoint = endpoint };
            db.PushSubscriptions.Add(sub);
        }
        sub.UserId = userId;
        sub.P256dh = p256dh;
        sub.Auth = auth;
        sub.UserAgent = userAgent is { Length: > 500 } ? userAgent[..500] : userAgent;
        await db.SaveChangesAsync(ct);
    }

    public Task RemoveSubscriptionAsync(Guid userId, string endpoint, CancellationToken ct = default) =>
        db.PushSubscriptions.Where(s => s.UserId == userId && s.Endpoint == endpoint).ExecuteDeleteAsync(ct);
}
