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

    /// <summary>Em <see cref="Modalidade.Fortalecimento"/> não há distância: só a duração é estimada.</summary>
    public static Estimativa Estimar(EstruturaTreino estrutura, AthleteZones? zonas = null, ModeloZonas? modelo = null,
        Modalidade modalidade = Modalidade.Corrida)
    {
        var limiar = zonas?.PaceLimiarSegKm is int l and > 0 ? l : PaceLimiarReferenciaSegKm;
        var refs = new AthleteZones { PaceLimiarSegKm = limiar, Zonas = zonas?.Zonas };
        var (dist, dur, completa) = Somar(estrutura.Passos, refs, modelo);
        if (modalidade == Modalidade.Fortalecimento) dist = 0;
        return new Estimativa(
            dist > 0 ? (int)Math.Round(dist, MidpointRounding.AwayFromZero) : null,
            dur > 0 ? (int)Math.Round(dur, MidpointRounding.AwayFromZero) : null,
            completa);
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
