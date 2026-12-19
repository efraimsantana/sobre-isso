using System.Globalization;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Prescription;

/// <summary>Formulário do treino de um atleta (avulso ou edição).</summary>
public class PrescricaoForm : TreinoForm
{
    /// <summary>yyyy-MM-dd (input date).</summary>
    public string? Data { get; set; }
    public string? Nota { get; set; }
    public Guid? TemplateId { get; set; }
}

public static class Datas
{
    public const string FormatoIso = "yyyy-MM-dd";

    public static bool TryLer(string? texto, out DateOnly data) =>
        DateOnly.TryParseExact(texto?.Trim(), FormatoIso, CultureInfo.InvariantCulture, DateTimeStyles.None, out data);

    public static string Iso(DateOnly d) => d.ToString(FormatoIso, CultureInfo.InvariantCulture);

    /// <summary>"seg, 01/03".</summary>
    public static string Curta(DateOnly d) => d.ToString("ddd, dd/MM", CultureInfo.GetCultureInfo("pt-BR"));

    /// <summary>"segunda-feira, 1 de março".</summary>
    public static string Longa(DateOnly d) => d.ToString("dddd, d 'de' MMMM", CultureInfo.GetCultureInfo("pt-BR"));

    public static DateOnly Hoje() => FusoBrasil.Hoje();

    public static DateOnly InicioDaSemana(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
}

/// <summary>Consultas de apoio às telas do treinador (atletas ativos e grupos para o envio).</summary>
public static class ConsultasTreinador
{
    public sealed record AtletaOpcao(Guid Id, string Nome);
    public sealed record GrupoOpcao(Guid Id, string Nome, string? Cor, int Atletas);

    public static Task<List<AtletaOpcao>> AtletasAtivosAsync(AppDbContext db, ICoachingAccess access, Guid coachId, CancellationToken ct = default)
    {
        var ativos = access.ActiveAthleteIds(coachId);
        return db.Users.AsNoTracking().Where(u => ativos.Contains(u.Id)).OrderBy(u => u.Nome)
            .Select(u => new AtletaOpcao(u.Id, u.Nome)).ToListAsync(ct);
    }

    public static Task<List<GrupoOpcao>> GruposAsync(AppDbContext db, ICoachingAccess access, Guid coachId, CancellationToken ct = default)
    {
        var ativos = access.ActiveAthleteIds(coachId);
        return db.AthleteGroups.AsNoTracking().Where(g => g.CoachId == coachId).OrderBy(g => g.Nome)
            .Select(g => new GrupoOpcao(g.Id, g.Nome, g.Cor, g.Membros.Count(m => ativos.Contains(m.AthleteId)))).ToListAsync(ct);
    }

    public static Task<string?> NomeAsync(AppDbContext db, Guid userId, CancellationToken ct = default) =>
        db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Nome).FirstOrDefaultAsync(ct);
}
