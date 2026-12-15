using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure.Email;
using Microsoft.AspNetCore.Identity;

namespace CnEndurance.Tests.Infrastructure;

public sealed record EmailEnviado(string Para, string Assunto, string Html, string? Link);

/// <summary>Captura e-mails em memória para os testes.</summary>
public sealed partial class FakeEmailSender : IEmailSender<ApplicationUser>, CnEndurance.Web.Infrastructure.Email.IEmailSender
{
    private readonly ConcurrentQueue<EmailEnviado> _enviados = new();

    public IReadOnlyList<EmailEnviado> Enviados => _enviados.ToList();

    public EmailEnviado? UltimoPara(string email) => _enviados.LastOrDefault(e => string.Equals(e.Para, email, StringComparison.OrdinalIgnoreCase));

    public Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        var link = LinkRegex().Match(htmlMessage) is { Success: true } m ? WebUtility.HtmlDecode(m.Groups[1].Value) : null;
        _enviados.Enqueue(new EmailEnviado(email, subject, htmlMessage, link));
        return Task.CompletedTask;
    }

    // Usa o mesmo template HTML de produção (que aplica HtmlEncode no href), para que os testes
    // peguem links codificados duas vezes (regressão do commit 6a6cd27).
    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) =>
        SendEmailAsync(email, "confirmacao", EmailTemplates.Botao($"Olá, {user.Nome}!", "Confirme seu e-mail.", "Confirmar e-mail", confirmationLink));

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
        SendEmailAsync(email, "reset", EmailTemplates.Botao($"Olá, {user.Nome}!", "Redefina sua senha.", "Redefinir senha", resetLink));

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
        SendEmailAsync(email, "reset-code", resetCode);

    [GeneratedRegex("href=\"([^\"]+)\"")]
    private static partial Regex LinkRegex();
}
