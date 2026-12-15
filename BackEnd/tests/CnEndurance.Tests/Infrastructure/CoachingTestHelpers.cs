using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Infrastructure;

/// <summary>Helpers dos testes da Fase 1 (Account/Coaching).</summary>
public static partial class CoachingTestHelpers
{
    /// <summary>Pega o token antiforgery de <paramref name="paginaComToken"/> e faz POST em <paramref name="url"/> (ex.: handler com id).</summary>
    public static async Task<HttpResponseMessage> PostComTokenAsync(this HttpClient client, string paginaComToken, string url,
        Dictionary<string, string>? campos = null)
    {
        var html = await client.GetStringAsync(paginaComToken);
        var token = AntiforgeryRegex().Match(html);
        if (!token.Success) throw new InvalidOperationException($"Token antiforgery não encontrado em {paginaComToken}.");
        campos ??= [];
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        return await client.PostAsync(url, new FormUrlEncodedContent(campos));
    }

    /// <summary>Atualiza o perfil de treinador (especialidades, aceitando alunos…).</summary>
    public static Task AjustarCoachAsync(this AppFixture app, Guid coachId, Action<CoachProfile> ajuste) =>
        app.WithDbAsync(async db =>
        {
            var p = await db.CoachProfiles.SingleAsync(c => c.UserId == coachId);
            ajuste(p);
            await db.SaveChangesAsync();
        });

    public static Task<CoachingRelationship?> VinculoAsync(this AppFixture app, Guid coachId, Guid athleteId) =>
        app.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<CnEndurance.Web.Data.AppDbContext>();
            return await db.CoachingRelationships.AsNoTracking()
                .Where(r => r.CoachId == coachId && r.AthleteId == athleteId)
                .OrderByDescending(r => r.SolicitadoEm).FirstOrDefaultAsync();
        });

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryRegex();
}
