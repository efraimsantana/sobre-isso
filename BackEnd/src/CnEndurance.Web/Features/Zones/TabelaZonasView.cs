using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Domain.Zones;

namespace CnEndurance.Web.Features.Zones;

/// <summary>
/// Linha da tabela "Minhas zonas" já formatada na unidade de quem vê. Corrida usa <see cref="Pace"/>;
/// ciclismo usa <see cref="Potencia"/> (watts) e <see cref="PotenciaPct"/> (% do FTP).
/// </summary>
public sealed record LinhaZona(string Codigo, string Nome, string Pace, string Fc, string Potencia, string PotenciaPct);

/// <summary>Modelo do partial Pages/Zones/_TabelaZonas.cshtml.</summary>
public sealed record TabelaZonasView(
    IReadOnlyList<LinhaZona> Linhas,
    Modalidade Modalidade,
    bool SemPace,
    bool SemFtp,
    bool SemFc,
    string? AtualizadoPor,
    DateTime? AtualizadoEm,
    MetodoFc MetodoFc)
{
    public bool Ciclismo => Modalidade == Modalidade.Ciclismo;

    /// <summary>Sem a referência principal da modalidade (pace de limiar ou FTP) e sem FC.</summary>
    public bool SemReferencias => (Ciclismo ? SemFtp : SemPace) && SemFc;

    public static TabelaZonasView Montar(AthleteZones? zonas, ModeloZonas? modeloTreinador, UnidadeDistancia unidade,
        string? atualizadoPor = null, Modalidade modalidade = Modalidade.Corrida)
    {
        var linhas = ZoneResolver.Tabela(zonas, modeloTreinador, unidade, modalidade)
            .Select(z => new LinhaZona(z.Codigo, z.Nome, Pace(z, unidade),
                Fc: Faixa(z.FcMin, z.FcMax, " bpm"),
                Potencia: Faixa(z.PotenciaMinW, z.PotenciaMaxW, " W"),
                PotenciaPct: Faixa(z.PotenciaPctMin, z.PotenciaPctMax, "% FTP")))
            .ToList();
        return new TabelaZonasView(
            linhas,
            modalidade,
            SemPace: zonas?.PaceLimiarSegKm is null,
            SemFtp: zonas?.FtpWatts is null,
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

    private static string Faixa(decimal? min, decimal? max, string sufixo)
    {
        static string N(decimal v) => v.ToString("0.#", UnitFormatter.Cultura);
        return (min, max) switch
        {
            (decimal a, decimal b) => $"{N(a)}–{N(b)}{sufixo}",
            (null, decimal b) => $"< {N(b)}{sufixo}",
            (decimal a, null) => $"≥ {N(a)}{sufixo}",
            _ => "–",
        };
    }
}
