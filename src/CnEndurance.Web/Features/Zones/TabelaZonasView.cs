using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Domain.Zones;

namespace CnEndurance.Web.Features.Zones;

/// <summary>Linha da tabela "Minhas zonas" já formatada na unidade de quem vê.</summary>
public sealed record LinhaZona(string Codigo, string Nome, string Pace, string Fc);

/// <summary>Modelo do partial Pages/Zones/_TabelaZonas.cshtml.</summary>
public sealed record TabelaZonasView(
    IReadOnlyList<LinhaZona> Linhas,
    bool SemPace,
    bool SemFc,
    string? AtualizadoPor,
    DateTime? AtualizadoEm,
    MetodoFc MetodoFc)
{
    public bool SemReferencias => SemPace && SemFc;

    public static TabelaZonasView Montar(AthleteZones? zonas, ModeloZonas? modeloTreinador, UnidadeDistancia unidade, string? atualizadoPor = null)
    {
        var linhas = ZoneResolver.Tabela(zonas, modeloTreinador, unidade)
            .Select(z => new LinhaZona(z.Codigo, z.Nome, Pace(z, unidade), Fc(z)))
            .ToList();
        return new TabelaZonasView(
            linhas,
            SemPace: zonas?.PaceLimiarSegKm is null,
            SemFc: linhas.All(l => l.Fc == "–"),
            atualizadoPor,
            zonas?.AtualizadoEm,
            zonas?.MetodoFc ?? MetodoFc.Limiar);
    }

    private static string Pace(ZonaResolvida z, UnidadeDistancia u) => (z.PaceRapidoSegKm, z.PaceLentoSegKm) switch
    {
        (int r, int l) => UnitFormatter.FormatarFaixaPace(r, l, u),
        (int r, null) => "> " + UnitFormatter.FormatarPace(r, u),
        (null, int l) => "< " + UnitFormatter.FormatarPace(l, u),
        _ => "–",
    };

    private static string Fc(ZonaResolvida z) => (z.FcMin, z.FcMax) switch
    {
        (int a, int b) => $"{a}–{b} bpm",
        (null, int b) => $"< {b} bpm",
        (int a, null) => $"≥ {a} bpm",
        _ => "–",
    };
}
