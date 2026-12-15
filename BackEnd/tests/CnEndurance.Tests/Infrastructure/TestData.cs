using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Infrastructure;

/// <summary>Helpers para criar dados e autenticar nos testes de integração.</summary>
public static partial class TestData
{
    public const string Senha = "SenhaForte123";

    public static string Email(string prefixo = "user") => $"{prefixo}-{Guid.NewGuid():N}@teste.local";

    /// <summary>Cria usuário confirmado com os papéis informados (e perfis correspondentes).</summary>
    public static Task<ApplicationUser> CriarUsuarioAsync(this AppFixture app, params string[] roles) =>
        app.WithScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var db = sp.GetRequiredService<AppDbContext>();
            var email = Email(roles.Length == 0 ? "user" : string.Join("-", roles).ToLowerInvariant());
            var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, Nome = "Teste " + email[..8], TermosAceitosVersao = "teste" };
            var r = await users.CreateAsync(user, Senha);
            if (!r.Succeeded) throw new InvalidOperationException(string.Join("; ", r.Errors.Select(e => e.Description)));
            if (roles.Length > 0) await users.AddToRolesAsync(user, roles);
            if (roles.Contains(Roles.Athlete)) db.AthleteProfiles.Add(new AthleteProfile { UserId = user.Id });
            if (roles.Contains(Roles.Coach)) db.CoachProfiles.Add(new CoachProfile { UserId = user.Id, CodigoConvite = CodigoConvite.Gerar() });
            await db.SaveChangesAsync();
            return user;
        });

    /// <summary>Cria um vínculo treinador–atleta com o status informado.</summary>
    public static Task<CoachingRelationship> VincularAsync(this AppFixture app, Guid coachId, Guid athleteId, CoachingStatus status = CoachingStatus.Active) =>
        app.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var rel = new CoachingRelationship { CoachId = coachId, AthleteId = athleteId, Status = status };
            db.CoachingRelationships.Add(rel);
            await db.SaveChangesAsync();
            return rel;
        });

    /// <summary>Faz login pelo formulário (com antiforgery). Retorna o cliente autenticado (cookies).</summary>
    public static async Task<HttpClient> LoginAsync(this AppFixture app, string email, string senha = Senha)
    {
        var client = app.CreateBrowser();
        var resp = await client.PostFormAsync("/Account/Login", new()
        {
            ["Input.Email"] = email,
            ["Input.Senha"] = senha,
            ["Input.Lembrar"] = "false",
        });
        if (resp.StatusCode != HttpStatusCode.Redirect)
            throw new InvalidOperationException($"Login falhou para {email}: {(int)resp.StatusCode}");
        return client;
    }

    /// <summary>GET na página para obter o token antiforgery e POST do formulário.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(this HttpClient client, string url, Dictionary<string, string> campos)
    {
        var get = await client.GetAsync(url);
        var html = await get.Content.ReadAsStringAsync();
        var token = AntiforgeryRegex().Match(html);
        if (!token.Success) throw new InvalidOperationException($"Token antiforgery não encontrado em {url} ({(int)get.StatusCode}).");
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        return await client.PostAsync(url, new FormUrlEncodedContent(campos));
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryRegex();
}
