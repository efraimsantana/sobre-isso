using CnEndurance.Web.Domain;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MimeKit;

namespace CnEndurance.Web.Infrastructure.Email;

/// <summary>
/// Envio de e-mail via SMTP (MailKit). Em dev aponta para o Mailpit.
/// Implementa IEmailSender (uso geral) e IEmailSender&lt;ApplicationUser&gt; (Identity).
/// </summary>
/// <summary>Envio de e-mail genérico (notificações, convites). Use este em vez de SmtpClient direto.</summary>
public interface IEmailSender
{
    Task SendEmailAsync(string email, string subject, string htmlMessage);
}

public sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    : IEmailSender, IEmailSender<ApplicationUser>
{
    private readonly EmailOptions _opt = options.Value;

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_opt.FromName, _opt.FromAddress));
        message.To.Add(MailboxAddress.Parse(email));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlMessage }.ToMessageBody();

        using var client = new SmtpClient();
        var security = Enum.TryParse<SecureSocketOptions>(_opt.Smtp.Security, true, out var s) ? s : SecureSocketOptions.None;
        await client.ConnectAsync(_opt.Smtp.Host, _opt.Smtp.Port, security);
        if (!string.IsNullOrEmpty(_opt.Smtp.Username))
            await client.AuthenticateAsync(_opt.Smtp.Username, _opt.Smtp.Password ?? "");
        await client.SendAsync(message);
        await client.DisconnectAsync(true);
        logger.LogInformation("E-mail '{Subject}' enviado", subject);
    }

    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) =>
        SendEmailAsync(email, "Confirme seu e-mail — CN Endurance",
            EmailTemplates.Botao($"Olá, {user.Nome}!", "Falta só confirmar seu e-mail para começar a treinar com a CN Endurance.", "Confirmar e-mail", confirmationLink));

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
        SendEmailAsync(email, "Redefinir senha — CN Endurance",
            EmailTemplates.Botao($"Olá, {user.Nome}!", "Recebemos um pedido para redefinir sua senha. Se não foi você, ignore este e-mail.", "Redefinir senha", resetLink));

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
        SendEmailAsync(email, "Código para redefinir senha — CN Endurance",
            EmailTemplates.Texto($"Olá, {user.Nome}!", $"Seu código: <strong>{System.Net.WebUtility.HtmlEncode(resetCode)}</strong>"));
}

public static class EmailTemplates
{
    public static string Texto(string titulo, string corpoHtml) => $"""
        <div style="font-family:Inter,Arial,sans-serif;max-width:520px;margin:auto;padding:24px;color:#0A0A0A">
          <h2 style="font-style:italic;margin:0 0 16px">CN <span style="color:#FD5602">ENDURANCE</span></h2>
          <p><strong>{System.Net.WebUtility.HtmlEncode(titulo)}</strong></p>
          <p>{corpoHtml}</p>
        </div>
        """;

    public static string Botao(string titulo, string texto, string rotulo, string link) => Texto(titulo,
        $"""{System.Net.WebUtility.HtmlEncode(texto)}</p><p><a href="{System.Net.WebUtility.HtmlEncode(link)}" style="display:inline-block;background:#FD5602;color:#0A0A0A;padding:12px 20px;border-radius:12px;font-weight:700;text-decoration:none">{rotulo}</a>""");
}
