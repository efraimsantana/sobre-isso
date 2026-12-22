using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Domain.Zones;

namespace CnEndurance.Web.Features.Catalog;

/// <summary>Distância (m) e duração (s) estimadas. <see cref="Completa"/> = false quando há passo "livre" (não somado).</summary>
public sealed record Estimativa(int? DistanciaM, int? DuracaoSeg, bool Completa)
{
    public static readonly Estimativa Vazia = new(null, null, true);

    /// <summary>"≈ 8,5 km · 52:00" na unidade de quem vê; null se não há nada estimável.</summary>
    public string? Texto(UnidadeDistancia unidade)
    {
        var partes = new List<string>();
        if (DistanciaM is int d and > 0) partes.Add(UnitFormatter.FormatarDistancia(d, unidade));
        if (DuracaoSeg is int s and > 0) partes.Add(UnitFormatter.FormatarDuracao(s));
        if (partes.Count == 0) return null;
        return "≈ " + string.Join(" · ", partes) + (Completa ? "" : " + livre");
    }
}

/// <summary>
/// Estimativa automática de distância/duração a partir da estrutura (§8 Fase 2). Puro, sem banco.
/// Para cada passo usa um pace: o alvo de pace (média da faixa); a zona convertida pelas referências do
/// atleta (ou por um limiar de referência de 5:00/km quando não há atleta, como no catálogo); senão um pace
/// típico do tipo de passo. Tempo → distância = tempo / pace; distância → tempo = distância × pace.
/// </summary>
public static class WorkoutEstimator
{
    /// <summary>Limiar usado quando não há referências do atleta (catálogo): 5:00/km.</summary>
    public const int PaceLimiarReferenciaSegKm = 300;

    /// <summary>Ciclismo: velocidade de referência (km/h) de Z1, Z2, Z3 e Z4 ou acima (docs/PLANO-CICLISMO.md §3.3).</summary>
    private static readonly double[] VelocidadeBikeKmh = [22, 27, 30, 33];
    /// <summary>Ciclismo: velocidade de passo sem zona nem potência (livre, FC, RPE).</summary>
    public const double VelocidadeBikePadraoKmh = 27;

    /// <summary>
    /// Em <see cref="Modalidade.Fortalecimento"/> não há distância: só a duração é estimada. Em <see cref="Modalidade.Ciclismo"/>
    /// tempo não vira distância (depende de terreno, vento e rolo); ver <see cref="SomarCiclismo"/>.
    /// </summary>
    public static Estimativa Estimar(EstruturaTreino estrutura, AthleteZones? zonas = null, ModeloZonas? modelo = null,
        Modalidade modalidade = Modalidade.Corrida)
    {
        if (modalidade == Modalidade.Ciclismo)
        {
            var (d, t, completaBike, soDistancia) = SomarCiclismo(estrutura.Passos, ZoneResolver.ModeloEfetivo(zonas, modelo, modalidade));
            return new Estimativa(soDistancia ? Arredondar(d) : null, Arredondar(t), completaBike);
        }

        var limiar = zonas?.PaceLimiarSegKm is int l and > 0 ? l : PaceLimiarReferenciaSegKm;
        var refs = new AthleteZones { PaceLimiarSegKm = limiar, Zonas = zonas?.Zonas };
        var (dist, dur, completa) = Somar(estrutura.Passos, refs, modelo);
        if (modalidade == Modalidade.Fortalecimento) dist = 0;
        return new Estimativa(Arredondar(dist), Arredondar(dur), completa);
    }

    private static int? Arredondar(double v) => v > 0 ? (int)Math.Round(v, MidpointRounding.AwayFromZero) : null;

    /// <summary>
    /// Ciclismo: passo por tempo soma só a duração; passo por distância soma a distância e estima o tempo pela velocidade
    /// de referência da zona. A distância total só vale se todos os passos forem por distância (<c>SoDistancia</c>).
    /// </summary>
    private static (double Dist, double Dur, bool Completa, bool SoDistancia) SomarCiclismo(List<PassoTreino> passos, ModeloZonas modelo)
    {
        double dist = 0, dur = 0;
        bool completa = true, soDistancia = true;
        foreach (var p in passos)
        {
            if (p.Tipo == TipoPasso.Repeticao)
            {
                var (d, t, c, s) = SomarCiclismo(p.Passos ?? [], modelo);
                var vezes = Math.Max(p.Vezes ?? 1, 1);
                dist += d * vezes;
                dur += t * vezes;
                completa &= c;
                soDistancia &= s;
                continue;
            }
            switch (p.Duracao)
            {
                case { Tipo: TipoDuracao.Tempo, Valor: int seg and > 0 }:
                    dur += seg;
                    soDistancia = false;
                    break;
                case { Tipo: TipoDuracao.Distancia, Valor: int m and > 0 }:
                    dist += m;
                    dur += m * 3.6 / VelocidadeBike(p.Alvo, modelo);
                    break;
                default:
                    completa = false;
                    soDistancia = false;
                    break;
            }
        }
        return (dist, dur, completa, soDistancia);
    }

    /// <summary>
    /// Velocidade de referência do passo em km/h: pela zona (média nas faixas "Z1-Z2"); alvo em % do FTP usa a zona do
    /// modelo em que cai o meio da faixa; sem zona, <see cref="VelocidadeBikePadraoKmh"/>.
    /// </summary>
    public static double VelocidadeBike(AlvoPasso? alvo, ModeloZonas modelo)
    {
        var codigos = alvo switch
        {
            { Tipo: TipoAlvo.Zona or TipoAlvo.ZonaFc, Valor: string zona } => zona.Split('-', StringSplitOptions.TrimEntries),
            { Tipo: TipoAlvo.Potencia } when (alvo.Min ?? alvo.Max) is int min =>
                modelo.Zonas.LastOrDefault(z => (z.PotenciaPctMin ?? (z.PotenciaPctMax is null ? null : 0)) <= (min + (alvo.Max ?? min)) / 2m)
                    is { } z ? [z.Codigo] : [],
            _ => Array.Empty<string>(),
        };
        var velocidades = codigos
            .Select(c => c.Length > 1 && int.TryParse(c.AsSpan(1), out var n) && n > 0 ? VelocidadeBikeKmh[Math.Min(n, VelocidadeBikeKmh.Length) - 1] : (double?)null)
            .OfType<double>().ToList();
        return velocidades.Count > 0 ? velocidades.Average() : VelocidadeBikePadraoKmh;
    }

    private static (double Dist, double Dur, bool Completa) Somar(List<PassoTreino> passos, AthleteZones refs, ModeloZonas? modelo)
    {
        double dist = 0, dur = 0;
        var completa = true;
        foreach (var p in passos)
        {
            if (p.Tipo == TipoPasso.Repeticao)
            {
                var (d, t, c) = Somar(p.Passos ?? [], refs, modelo);
                var vezes = Math.Max(p.Vezes ?? 1, 1);
                dist += d * vezes;
                dur += t * vezes;
                completa &= c;
                continue;
            }

            if (p.Exercicio is { } ex)
            {
                dur += ex.DuracaoEstimadaSeg();
                continue;
            }

            var parado = p.Tipo is TipoPasso.Descanso or TipoPasso.Exercicio or TipoPasso.Outro;
            var pace = PaceDoPasso(p, refs, modelo);
            switch (p.Duracao)
            {
                case { Tipo: TipoDuracao.Tempo, Valor: int seg and > 0 }:
                    dur += seg;
                    if (!parado) dist += seg * 1000.0 / pace;
                    break;
                case { Tipo: TipoDuracao.Distancia, Valor: int m and > 0 }:
                    dist += m;
                    dur += m * pace / 1000.0;
                    break;
                default:
                    completa = false;
                    break;
            }
        }
        return (dist, dur, completa);
    }

    /// <summary>Pace estimado do passo em s/km (sempre &gt; 0).</summary>
    public static double PaceDoPasso(PassoTreino passo, AthleteZones refs, ModeloZonas? modelo)
    {
        var limiar = refs.PaceLimiarSegKm ?? PaceLimiarReferenciaSegKm;
        var alvo = passo.Alvo;
        if (alvo is { Tipo: TipoAlvo.Pace } && (alvo.Min ?? alvo.Max) is int)
            return ((alvo.Min ?? alvo.Max)!.Value + (alvo.Max ?? alvo.Min)!.Value) / 2.0;

        if (alvo is { Tipo: TipoAlvo.Zona, Valor: string zona }
            && ZoneResolver.Resolver(zona, refs, modelo, UnidadeDistancia.Km) is { } z)
        {
            return (z.PaceRapidoSegKm, z.PaceLentoSegKm) switch
            {
                (int r, int len) => (r + len) / 2.0,
                (int r, null) => r * 1.08,     // zona aberta do lado lento (Z1): um pouco mais lento que o limite
                (null, int len) => len * 0.95, // zona aberta do lado rápido (Z5)
                _ => PacePorTipo(passo.Tipo, limiar),
            };
        }
        return PacePorTipo(passo.Tipo, limiar);
    }

    private static double PacePorTipo(TipoPasso tipo, int limiar) => tipo switch
    {
        TipoPasso.Tiro => limiar * 0.97,
        TipoPasso.Recuperacao => limiar * 1.30,
        TipoPasso.Aquecimento or TipoPasso.Desaquecimento => limiar * 1.25,
        _ => limiar * 1.20,
    };
}
