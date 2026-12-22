using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Domain.Zones;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CnEndurance.Web.Features.Zones;

/// <summary>Campos do formulário de zonas (pace na unidade de quem edita). Usado em /zonas e /atletas/{id}/zonas.</summary>
public class ZonasForm
{
    /// <summary>Define os campos exibidos (pace na corrida, FTP no ciclismo). Vem da aba, nunca do formulário.</summary>
    [BindNever] public Modalidade Modalidade { get; set; } = Modalidade.Corrida;
    /// <summary>Ciclismo: FTP em watts.</summary>
    public int? FtpWatts { get; set; }
    /// <summary>"4:30" na unidade do usuário (min/km ou min/mi).</summary>
    public string? PaceLimiar { get; set; }
    public int? FcLimiar { get; set; }
    public int? FcMax { get; set; }
    public int? FcRepouso { get; set; }
    public MetodoFc MetodoFc { get; set; } = MetodoFc.Limiar;
    /// <summary>Marcado = usar os limites de <see cref="Zonas"/> em vez do modelo do treinador.</summary>
    public bool Personalizar { get; set; }
    public List<DefinicaoZona> Zonas { get; set; } = [];

    public static ZonasForm De(AthleteZones? zonas, ModeloZonas? modeloBase, UnidadeDistancia unidade,
        Modalidade modalidade = Modalidade.Corrida) => new()
    {
        Modalidade = modalidade,
        FtpWatts = zonas?.FtpWatts,
        PaceLimiar = zonas?.PaceLimiarSegKm is int p ? UnitFormatter.FormatarPace(p, unidade, comSufixo: false) : null,
        FcLimiar = zonas?.FcLimiar,
        FcMax = zonas?.FcMax,
        FcRepouso = zonas?.FcRepouso,
        MetodoFc = zonas?.MetodoFc ?? MetodoFc.Limiar,
        Personalizar = zonas?.Zonas is { Zonas.Count: > 0 },
        Zonas = ZoneResolver.ModeloEfetivo(zonas, modeloBase, modalidade).Zonas.ToList(),
    };

    /// <summary>Converte para <see cref="ZonasInput"/>; erros de leitura (ex.: pace "4,30") vão em <paramref name="erros"/>.</summary>
    public ZonasInput ParaInput(UnidadeDistancia unidade, List<string> erros)
    {
        int? pace = null;
        if (!string.IsNullOrWhiteSpace(PaceLimiar))
        {
            if (UnitFormatter.TryParsePace(PaceLimiar, unidade, out var seg)) pace = seg;
            else erros.Add($"Pace de limiar inválido. Use o formato 4:30 (min:seg por {UnitFormatter.Sufixo(unidade)}).");
        }
        return new ZonasInput(pace, FcLimiar, FcMax, FcRepouso, MetodoFc,
            Personalizar && Zonas.Count > 0 ? new ModeloZonas { Zonas = Zonas } : null, FtpWatts);
    }

    public static string RotuloMetodo(MetodoFc m) => m switch
    {
        MetodoFc.Limiar => "% da FC de limiar",
        MetodoFc.PercentualMax => "% da FC máxima",
        MetodoFc.Karvonen => "Karvonen (FC de reserva)",
        _ => m.ToString(),
    };
}

/// <summary>Modelo do partial Pages/Zones/_ModeloZonasCampos.cshtml.</summary>
public sealed record ModeloZonasCamposView(List<DefinicaoZona> Zonas, string Prefixo, Modalidade Modalidade = Modalidade.Corrida);
