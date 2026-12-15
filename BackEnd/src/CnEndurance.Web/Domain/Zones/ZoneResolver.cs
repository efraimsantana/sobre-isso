using CnEndurance.Web.Domain.Units;

namespace CnEndurance.Web.Domain.Zones;

/// <summary>Faixa de pace/FC calculada para uma zona e um atleta.</summary>
public sealed record ZonaResolvida(
    string Codigo,
    string Nome,
    int? PaceRapidoSegKm,
    int? PaceLentoSegKm,
    int? FcMin,
    int? FcMax,
    string Texto)
{
    /// <summary>Atleta sem referências (pace de limiar / FC): mostrar só a zona e um aviso para o treinador preencher.</summary>
    public bool SemReferencias => PaceRapidoSegKm is null && PaceLentoSegKm is null && FcMin is null && FcMax is null;
}

/// <summary>
/// Resolve zonas na exibição (§4.7 b): o treino guarda "Z4" e aqui viramos "Z4 · 4:35–4:50/km · 162–171 bpm"
/// usando o AthleteZones ATUAL do atleta. Puro, sem acesso a banco.
/// </summary>
public static class ZoneResolver
{
    /// <summary>
    /// Resolve "Z4" ou uma faixa "Z1-Z2". Retorna null se o código não existir no modelo.
    /// </summary>
    /// <param name="valorZona">Código da zona ou faixa ("Z1-Z2").</param>
    /// <param name="zonas">Referências do atleta (pode ser null = sem cadastro).</param>
    /// <param name="modeloTreinador">Modelo padrão do treinador; se null usa <see cref="ModeloZonas.Padrao"/>. A sobrescrita do atleta (AthleteZones.Zonas) tem prioridade.</param>
    /// <param name="unidade">Unidade de exibição do usuário que está vendo.</param>
    public static ZonaResolvida? Resolver(string valorZona, AthleteZones? zonas, ModeloZonas? modeloTreinador, UnidadeDistancia unidade)
    {
        var modelo = ModeloEfetivo(zonas, modeloTreinador);
        var codigos = valorZona.Split('-', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (codigos.Length is 0 or > 2) return null;

        var defs = new List<DefinicaoZona>();
        foreach (var c in codigos)
        {
            var def = modelo.Zonas.FirstOrDefault(z => string.Equals(z.Codigo, c, StringComparison.OrdinalIgnoreCase));
            if (def is null) return null;
            defs.Add(def);
        }

        var combinada = Combinar(defs);
        var codigo = string.Join("-", defs.Select(d => d.Codigo).Distinct());
        var nome = string.Join(" / ", defs.Select(d => d.Nome).Distinct());

        int? paceRapido = null, paceLento = null;
        if (zonas?.PaceLimiarSegKm is int limiar and > 0)
        {
            paceRapido = combinada.PacePctMin is decimal min ? Arredondar(limiar * min / 100m) : null;
            paceLento = combinada.PacePctMax is decimal max ? Arredondar(limiar * max / 100m) : null;
        }

        var (fcMin, fcMax) = ResolverFc(combinada, zonas);

        var partes = new List<string> { codigo };
        if (FormatarPace(paceRapido, paceLento, unidade) is string p) partes.Add(p);
        if (FormatarFc(fcMin, fcMax) is string f) partes.Add(f);

        return new ZonaResolvida(codigo, nome, paceRapido, paceLento, fcMin, fcMax, string.Join(" · ", partes));
    }

    /// <summary>Tabela completa de zonas do atleta (tela "Minhas zonas").</summary>
    public static IReadOnlyList<ZonaResolvida> Tabela(AthleteZones? zonas, ModeloZonas? modeloTreinador, UnidadeDistancia unidade) =>
        ModeloEfetivo(zonas, modeloTreinador).Zonas
            .Select(z => Resolver(z.Codigo, zonas, modeloTreinador, unidade)!)
            .ToList();

    public static ModeloZonas ModeloEfetivo(AthleteZones? zonas, ModeloZonas? modeloTreinador) =>
        zonas?.Zonas is { Zonas.Count: > 0 } sobrescrita ? sobrescrita
        : modeloTreinador is { Zonas.Count: > 0 } ? modeloTreinador
        : ModeloZonas.Padrao();

    private static (int? Min, int? Max) ResolverFc(DefinicaoZona z, AthleteZones? zonas)
    {
        if (zonas is null) return (null, null);
        switch (zonas.MetodoFc)
        {
            case MetodoFc.Limiar when zonas.FcLimiar is int lim and > 0:
                return (Pct(lim, z.FcPctMin), Pct(lim, z.FcPctMax));
            case MetodoFc.PercentualMax when zonas.FcMax is int max and > 0:
                return (Pct(max, z.FcMaxPctMin), Pct(max, z.FcMaxPctMax));
            case MetodoFc.Karvonen when zonas.FcMax is int max and > 0 && zonas.FcRepouso is int rep and > 0 && max > rep:
                var reserva = max - rep;
                return (z.FcMaxPctMin is decimal a ? rep + Arredondar(reserva * a / 100m) : null,
                        z.FcMaxPctMax is decimal b ? rep + Arredondar(reserva * b / 100m) : null);
            default:
                return (null, null);
        }

        static int? Pct(int referencia, decimal? pct) => pct is decimal p ? Arredondar(referencia * p / 100m) : null;
    }

    /// <summary>Une zonas de uma faixa: limite mais amplo de cada lado; um lado aberto em qualquer zona fica aberto.</summary>
    private static DefinicaoZona Combinar(List<DefinicaoZona> defs)
    {
        if (defs.Count == 1) return defs[0];
        return new DefinicaoZona
        {
            PacePctMin = MinOuAberto(defs.Select(d => d.PacePctMin)),
            PacePctMax = MaxOuAberto(defs.Select(d => d.PacePctMax)),
            FcPctMin = MinOuAberto(defs.Select(d => d.FcPctMin)),
            FcPctMax = MaxOuAberto(defs.Select(d => d.FcPctMax)),
            FcMaxPctMin = MinOuAberto(defs.Select(d => d.FcMaxPctMin)),
            FcMaxPctMax = MaxOuAberto(defs.Select(d => d.FcMaxPctMax)),
        };

        static decimal? MinOuAberto(IEnumerable<decimal?> v) => v.Any(x => x is null) ? null : v.Min();
        static decimal? MaxOuAberto(IEnumerable<decimal?> v) => v.Any(x => x is null) ? null : v.Max();
    }

    private static string? FormatarPace(int? rapido, int? lento, UnidadeDistancia unidade) => (rapido, lento) switch
    {
        (int r, int l) => UnitFormatter.FormatarFaixaPace(r, l, unidade),
        (int r, null) => "> " + UnitFormatter.FormatarPace(r, unidade),   // só limite rápido: mais lento que r (ex.: Z1)
        (null, int l) => "< " + UnitFormatter.FormatarPace(l, unidade),   // só limite lento: mais rápido que l (ex.: Z5)
        _ => null,
    };

    private static string? FormatarFc(int? min, int? max) => (min, max) switch
    {
        (int a, int b) => $"{a}–{b} bpm",
        (null, int b) => $"< {b} bpm",
        (int a, null) => $"≥ {a} bpm",
        _ => null,
    };

    private static int Arredondar(decimal v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
}
