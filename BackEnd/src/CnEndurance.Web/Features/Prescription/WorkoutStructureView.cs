using System.Text.RegularExpressions;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Domain.Zones;
using CnEndurance.Web.Features.Catalog;

namespace CnEndurance.Web.Features.Prescription;

/// <summary>Passo pronto para exibir (textos já convertidos para o atleta e a unidade de quem vê).</summary>
public sealed record PassoView(
    TipoPasso Tipo,
    string Rotulo,
    string Icone,
    string? Duracao,
    string? Alvo,
    // Classe CSS da zona ("cn-zone-z4") quando o alvo é zona.
    string? ZonaCss,
    string? ZonaCodigo,
    string? Observacao,
    int? Vezes,
    IReadOnlyList<PassoView> Filhos);

/// <summary>Modelo do partial <c>Pages/Shared/_WorkoutStructure.cshtml</c>.</summary>
public sealed record EstruturaView(
    IReadOnlyList<PassoView> Passos,
    string? Observacoes,
    Estimativa Estimativa,
    UnidadeDistancia Unidade,
    // Há alvo por zona e o atleta não tem referências → mostrar aviso para o treinador preencher (§4.7 b).
    bool AvisoSemZonas,
    // Renderizado para um atleta específico (zonas convertidas) ou genérico (catálogo).
    bool ParaAtleta)
{
    public bool Vazia => Passos.Count == 0 && string.IsNullOrWhiteSpace(Observacoes);
}

/// <summary>
/// Monta a visualização de uma estrutura de treino (§4.6) — puro, sem banco. Zonas são resolvidas aqui,
/// na exibição, com as referências ATUAIS do atleta (§4.7 b). Para carregar zonas/modelo do banco use
/// <see cref="IWorkoutStructureViewService"/>.
/// </summary>
public static partial class WorkoutStructureRenderer
{
    /// <param name="zonas">Referências do atleta (null = sem cadastro ou visualização genérica).</param>
    /// <param name="modeloTreinador">Modelo do treinador que prescreveu (null = padrão).</param>
    /// <param name="unidade">Unidade de quem está vendo.</param>
    /// <param name="paraAtleta">false = catálogo/visualização genérica (sem aviso de zonas).</param>
    /// <param name="modalidade">Em Fortalecimento, exercício vira linha de planilha e repetição vira "N voltas".</param>
    public static EstruturaView Montar(EstruturaTreino estrutura, AthleteZones? zonas, ModeloZonas? modeloTreinador, UnidadeDistancia unidade,
        bool paraAtleta = true, Modalidade modalidade = Modalidade.Corrida)
    {
        var temZona = false;
        var passos = estrutura.Passos.Select(p => Passo(p, zonas, modeloTreinador, unidade, modalidade, ref temZona)).ToList();
        var semReferencias = zonas is null
            || (zonas.PaceLimiarSegKm is null && zonas.FcLimiar is null && zonas.FcMax is null);
        return new EstruturaView(
            passos,
            estrutura.Observacoes,
            WorkoutEstimator.Estimar(estrutura, paraAtleta ? zonas : null, modeloTreinador, modalidade),
            unidade,
            AvisoSemZonas: paraAtleta && temZona && semReferencias,
            ParaAtleta: paraAtleta);
    }

    private static PassoView Passo(PassoTreino p, AthleteZones? zonas, ModeloZonas? modelo, UnidadeDistancia unidade, Modalidade modalidade, ref bool temZona)
    {
        if (p.Tipo == TipoPasso.Repeticao)
        {
            var filhos = new List<PassoView>();
            foreach (var f in p.Passos ?? []) filhos.Add(Passo(f, zonas, modelo, unidade, modalidade, ref temZona));
            var vezes = p.Vezes ?? 1;
            var rotulo = modalidade == Modalidade.Fortalecimento ? $"{vezes} {(vezes == 1 ? "volta" : "voltas")}" : $"{vezes}×";
            return new PassoView(p.Tipo, rotulo, RotulosPasso.Icone(p.Tipo), null, null, null, null, p.Observacao, vezes, filhos);
        }
        if (p.Exercicio is { } ex)
        {
            var nome = string.IsNullOrWhiteSpace(ex.Nome) ? RotulosPasso.Tipo(p.Tipo) : ex.Nome;
            return new PassoView(p.Tipo, nome, RotulosPasso.Icone(p.Tipo), null, UnitFormatter.FormatarExercicio(ex),
                null, null, p.Observacao, null, []);
        }

        string? zonaCss = null, zonaCodigo = null;
        string? alvo = null;
        if (p.Alvo is { } a)
        {
            if (a.Tipo == TipoAlvo.Zona && !string.IsNullOrWhiteSpace(a.Valor))
            {
                temZona = true;
                zonaCodigo = a.Valor;
                zonaCss = PrimeiraZonaRegex().Match(a.Valor) is { Success: true } m ? $"cn-zone-z{m.Groups[1].Value}" : null;
            }
            alvo = TextoAlvo(a, zonas, modelo, unidade);
        }
        return new PassoView(p.Tipo, RotulosPasso.Tipo(p.Tipo), RotulosPasso.Icone(p.Tipo), TextoDuracao(p.Duracao, unidade),
            alvo, zonaCss, zonaCodigo, p.Observacao, null, []);
    }

    public static string? TextoDuracao(DuracaoPasso? d, UnidadeDistancia unidade) => d switch
    {
        { Tipo: TipoDuracao.Tempo, Valor: int s } => UnitFormatter.FormatarDuracao(s),
        { Tipo: TipoDuracao.Distancia, Valor: int m } => UnitFormatter.FormatarDistanciaPasso(m, unidade),
        { Tipo: TipoDuracao.Livre } => "Livre",
        _ => null,
    };

    /// <summary>Texto do alvo: zona → "Z4 · 4:27–4:44/km · 160–168 bpm" (ou só "Z4" sem referências); pace/FC/RPE fixos.</summary>
    public static string? TextoAlvo(AlvoPasso a, AthleteZones? zonas, ModeloZonas? modelo, UnidadeDistancia unidade) => a.Tipo switch
    {
        TipoAlvo.Zona when !string.IsNullOrWhiteSpace(a.Valor) =>
            ZoneResolver.Resolver(a.Valor, zonas, modelo, unidade)?.Texto ?? a.Valor,
        TipoAlvo.Pace => (a.Min, a.Max) switch
        {
            (int x, int y) when x != y => UnitFormatter.FormatarFaixaPace(x, y, unidade),
            (int x, _) => UnitFormatter.FormatarPace(x, unidade),
            (null, int y) => UnitFormatter.FormatarPace(y, unidade),
            _ => null,
        },
        TipoAlvo.Fc => Faixa(a.Min, a.Max, " bpm"),
        TipoAlvo.Rpe => Faixa(a.Min, a.Max, "") is string r ? "RPE " + r : null,
        TipoAlvo.Livre => null,
        _ => null,
    };

    private static string? Faixa(int? min, int? max, string sufixo) => (min, max) switch
    {
        (int x, int y) when x != y => $"{x}–{y}{sufixo}",
        (int x, _) => $"{x}{sufixo}",
        (null, int y) => $"{y}{sufixo}",
        _ => null,
    };

    [GeneratedRegex(@"[Zz]([1-9])")]
    private static partial Regex PrimeiraZonaRegex();
}
