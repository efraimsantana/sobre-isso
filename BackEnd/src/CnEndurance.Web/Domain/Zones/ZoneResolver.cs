using CnEndurance.Web.Domain.Units;

namespace CnEndurance.Web.Domain.Zones;

/// <summary>
/// O que exibir de uma zona. Completa: tudo o que o modelo tiver (pace, potência, FC; tela de zonas e corrida).
/// Potencia: só %FTP/watts (alvo Zona no ciclismo). Fc: só bpm (alvo ZonaFc).
/// </summary>
public enum BaseZona { Completa, Potencia, Fc }

/// <summary>Faixa de pace/potência/FC calculada para uma zona e um atleta.</summary>
public sealed record ZonaResolvida(
    string Codigo,
    string Nome,
    int? PaceRapidoSegKm,
    int? PaceLentoSegKm,
    int? FcMin,
    int? FcMax,
    string Texto,
    int? PotenciaMinW = null,
    int? PotenciaMaxW = null,
    decimal? PotenciaPctMin = null,
    decimal? PotenciaPctMax = null)
{
    /// <summary>Atleta sem referências (pace de limiar / FTP / FC): mostrar só a zona e um aviso para o treinador preencher.</summary>
    public bool SemReferencias => PaceRapidoSegKm is null && PaceLentoSegKm is null && FcMin is null && FcMax is null
        && PotenciaMinW is null && PotenciaMaxW is null;

    /// <summary>Zona com faixa de potência no modelo, mas atleta sem FTP (mostrar "cadastre o FTP para ver os watts").</summary>
    public bool SemFtp => (PotenciaPctMin is not null || PotenciaPctMax is not null) && PotenciaMinW is null && PotenciaMaxW is null;
}

/// <summary>
/// Resolve zonas na exibição (§4.7 b): o treino guarda "Z4" e aqui viramos "Z4 · 4:35–4:50/km · 162–171 bpm"
/// (corrida) ou "Z4 · 228–263 W" (ciclismo, base potência) usando o AthleteZones ATUAL do atleta.
/// Puro, sem acesso a banco.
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
    /// <param name="modalidade">Modalidade do treino/zonas: define o modelo efetivo (<see cref="ModeloEfetivo"/>).</param>
    /// <param name="baseZona">O que entra no texto (<see cref="BaseZona"/>).</param>
    public static ZonaResolvida? Resolver(string valorZona, AthleteZones? zonas, ModeloZonas? modeloTreinador, UnidadeDistancia unidade,
        Modalidade modalidade = Modalidade.Corrida, BaseZona baseZona = BaseZona.Completa)
    {
        var modelo = ModeloEfetivo(zonas, modeloTreinador, modalidade);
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

        int? potMin = null, potMax = null;
        if (zonas?.FtpWatts is int ftp and > 0)
        {
            potMin = combinada.PotenciaPctMin is decimal a ? UnitFormatter.WattsDoFtp(ftp, a) : null;
            potMax = combinada.PotenciaPctMax is decimal b ? UnitFormatter.WattsDoFtp(ftp, b) : null;
        }

        var (fcMin, fcMax) = ResolverFc(combinada, zonas);

        var partes = new List<string> { codigo };
        if (baseZona == BaseZona.Completa && FormatarPace(paceRapido, paceLento, unidade) is string p) partes.Add(p);
        if (baseZona != BaseZona.Fc)
        {
            if (FormatarFaixa(potMin, potMax, " W") is string w) partes.Add(w);
            else if (baseZona == BaseZona.Potencia && FormatarPotenciaPct(combinada.PotenciaPctMin, combinada.PotenciaPctMax) is string pct) partes.Add(pct);
        }
        if (baseZona != BaseZona.Potencia && FormatarFaixa(fcMin, fcMax, " bpm") is string f) partes.Add(f);

        return new ZonaResolvida(codigo, nome, paceRapido, paceLento, fcMin, fcMax, string.Join(" · ", partes),
            potMin, potMax, combinada.PotenciaPctMin, combinada.PotenciaPctMax);
    }

    /// <summary>Tabela completa de zonas do atleta (tela "Minhas zonas").</summary>
    public static IReadOnlyList<ZonaResolvida> Tabela(AthleteZones? zonas, ModeloZonas? modeloTreinador, UnidadeDistancia unidade,
        Modalidade modalidade = Modalidade.Corrida) =>
        ModeloEfetivo(zonas, modeloTreinador, modalidade).Zonas
            .Select(z => Resolver(z.Codigo, zonas, modeloTreinador, unidade, modalidade)!)
            .ToList();

    /// <summary>
    /// Modelo usado para a modalidade: sobrescrita do atleta (AthleteZones.Zonas da linha da modalidade) &gt; modelo do
    /// treinador &gt; padrão. No ciclismo o modelo do treinador (de corrida, CoachProfile.ModeloZonasPadrao) é ignorado
    /// e o padrão é <see cref="ModeloZonas.PadraoCiclismo"/> (modelo de bike do treinador fica para a C2).
    /// </summary>
    public static ModeloZonas ModeloEfetivo(AthleteZones? zonas, ModeloZonas? modeloTreinador, Modalidade modalidade = Modalidade.Corrida) =>
        zonas?.Zonas is { Zonas.Count: > 0 } sobrescrita ? sobrescrita
        : modalidade != Modalidade.Ciclismo && modeloTreinador is { Zonas.Count: > 0 } ? modeloTreinador
        : ModeloZonas.PadraoDe(modalidade);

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
            PotenciaPctMin = MinOuAberto(defs.Select(d => d.PotenciaPctMin)),
            PotenciaPctMax = MaxOuAberto(defs.Select(d => d.PotenciaPctMax)),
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

    private static string? FormatarFaixa(int? min, int? max, string sufixo) => (min, max) switch
    {
        (int a, int b) => $"{a}–{b}{sufixo}",
        (null, int b) => $"< {b}{sufixo}",
        (int a, null) => $"≥ {a}{sufixo}",
        _ => null,
    };

    private static string? FormatarPotenciaPct(decimal? min, decimal? max) => (min, max) switch
    {
        (decimal a, decimal b) => UnitFormatter.FormatarFaixaPotenciaPct((int)a, (int)b),
        (null, decimal b) => $"< {b:0}% FTP",
        (decimal a, null) => $"≥ {a:0}% FTP",
        _ => null,
    };

    private static int Arredondar(decimal v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
}
