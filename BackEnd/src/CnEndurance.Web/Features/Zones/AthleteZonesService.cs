using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Zones;

/// <summary>Resultado de salvar zonas: <see cref="Permitido"/> = false → responder 404.</summary>
public sealed record SalvarZonasResultado(bool Permitido, IReadOnlyList<string> Erros)
{
    public bool Ok => Permitido && Erros.Count == 0;
}

/// <summary>
/// Zonas do atleta (§4.1 AthleteZones) e modelo padrão do treinador (CoachProfile.ModeloZonasPadrao).
/// A conversão zona → pace/potência/FC é feita na exibição pelo <see cref="Domain.Zones.ZoneResolver"/>.
/// </summary>
public interface IAthleteZonesService
{
    /// <summary>Referências atuais do atleta (sem checar permissão — use em código que já autorizou).</summary>
    Task<AthleteZones?> ObterAsync(Guid athleteId, Modalidade modalidade = Modalidade.Corrida, CancellationToken ct = default);

    /// <summary>Referências de vários atletas de uma vez (pré-visualização de envio, listas).</summary>
    Task<IReadOnlyDictionary<Guid, AthleteZones>> ObterVariosAsync(IEnumerable<Guid> athleteIds, Modalidade modalidade = Modalidade.Corrida, CancellationToken ct = default);

    /// <summary>Salva as referências. Quem pode: o próprio atleta ou treinador com vínculo ativo (§5). Registra AtualizadoPorId.</summary>
    Task<SalvarZonasResultado> SalvarAsync(Guid athleteId, Guid editorId, ZonasInput input, Modalidade modalidade = Modalidade.Corrida, CancellationToken ct = default);

    /// <summary>Modelo de zonas padrão do treinador (null = não personalizado → ModeloZonas.Padrao()).</summary>
    Task<ModeloZonas?> ModeloDoTreinadorAsync(Guid coachId, CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, ModeloZonas?>> ModelosDosTreinadoresAsync(IEnumerable<Guid> coachIds, CancellationToken ct = default);

    /// <summary>Salva (ou, com null, restaura) o modelo padrão do treinador.</summary>
    Task<IReadOnlyList<string>> SalvarModeloAsync(Guid coachId, ModeloZonas? modelo, CancellationToken ct = default);

    /// <summary>
    /// Modelo a usar na tela "Minhas zonas" do atleta quando não há sobrescrita: o do treinador quando ele tem
    /// exatamente um treinador ativo; senão o padrão. Nos treinos vale o modelo do treinador que prescreveu.
    /// </summary>
    Task<ModeloZonas?> ModeloParaAtletaAsync(Guid athleteId, CancellationToken ct = default);
}

public sealed class AthleteZonesService(AppDbContext db, ICoachingAccess access, IModalidades modalidades) : IAthleteZonesService
{
    public Task<AthleteZones?> ObterAsync(Guid athleteId, Modalidade modalidade = Modalidade.Corrida, CancellationToken ct = default) =>
        db.AthleteZones.AsNoTracking().FirstOrDefaultAsync(z => z.AthleteId == athleteId && z.Modalidade == modalidade, ct);

    public async Task<IReadOnlyDictionary<Guid, AthleteZones>> ObterVariosAsync(IEnumerable<Guid> athleteIds, Modalidade modalidade = Modalidade.Corrida, CancellationToken ct = default)
    {
        var ids = athleteIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<Guid, AthleteZones>();
        return await db.AthleteZones.AsNoTracking()
            .Where(z => ids.Contains(z.AthleteId) && z.Modalidade == modalidade)
            .ToDictionaryAsync(z => z.AthleteId, ct);
    }

    public async Task<SalvarZonasResultado> SalvarAsync(Guid athleteId, Guid editorId, ZonasInput input, Modalidade modalidade = Modalidade.Corrida, CancellationToken ct = default)
    {
        if (!await access.CanEditAthleteZonesAsync(editorId, athleteId, ct)) return new(false, []);
        if (!modalidades.EstaHabilitada(modalidade)) return new(true, ["Modalidade não habilitada."]);
        if (!ZonasModalidade.TemZonas(modalidade)) return new(true, ["Esta modalidade não usa zonas."]);

        var erros = ZonasValidator.Validar(input, modalidade);
        if (erros.Count > 0) return new(true, erros);

        var zonas = await db.AthleteZones.FirstOrDefaultAsync(z => z.AthleteId == athleteId && z.Modalidade == modalidade, ct);
        if (zonas is null)
        {
            zonas = new AthleteZones { AthleteId = athleteId, Modalidade = modalidade };
            db.AthleteZones.Add(zonas);
        }
        zonas.PaceLimiarSegKm = input.PaceLimiarSegKm;
        zonas.FtpWatts = input.FtpWatts;
        zonas.FcLimiar = input.FcLimiar;
        zonas.FcMax = input.FcMax;
        zonas.FcRepouso = input.FcRepouso;
        zonas.MetodoFc = input.MetodoFc;
        zonas.Zonas = input.Sobrescrita is { Zonas.Count: > 0 } ? input.Sobrescrita : null;
        zonas.AtualizadoEm = DateTime.UtcNow;
        zonas.AtualizadoPorId = editorId;
        await db.SaveChangesAsync(ct);
        return new(true, []);
    }

    public async Task<ModeloZonas?> ModeloDoTreinadorAsync(Guid coachId, CancellationToken ct = default) =>
        await db.CoachProfiles.AsNoTracking().Where(p => p.UserId == coachId).Select(p => p.ModeloZonasPadrao).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, ModeloZonas?>> ModelosDosTreinadoresAsync(IEnumerable<Guid> coachIds, CancellationToken ct = default)
    {
        var ids = coachIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<Guid, ModeloZonas?>();
        var lista = await db.CoachProfiles.AsNoTracking().Where(p => ids.Contains(p.UserId))
            .Select(p => new { p.UserId, p.ModeloZonasPadrao }).ToListAsync(ct);
        return lista.ToDictionary(x => x.UserId, x => x.ModeloZonasPadrao);
    }

    public async Task<IReadOnlyList<string>> SalvarModeloAsync(Guid coachId, ModeloZonas? modelo, CancellationToken ct = default)
    {
        if (modelo is not null)
        {
            var erros = ZonasValidator.ValidarModelo(modelo);
            if (erros.Count > 0) return erros;
        }
        var perfil = await db.CoachProfiles.FirstOrDefaultAsync(p => p.UserId == coachId, ct);
        if (perfil is null) return ["Ative o perfil de treinador para configurar o modelo de zonas."];
        perfil.ModeloZonasPadrao = modelo;
        await db.SaveChangesAsync(ct);
        return [];
    }

    public async Task<ModeloZonas?> ModeloParaAtletaAsync(Guid athleteId, CancellationToken ct = default)
    {
        var coachIds = await db.CoachingRelationships
            .Where(r => r.AthleteId == athleteId && r.Status == CoachingStatus.Active)
            .Select(r => r.CoachId).Take(2).ToListAsync(ct);
        return coachIds.Count == 1 ? await ModeloDoTreinadorAsync(coachIds[0], ct) : null;
    }
}
