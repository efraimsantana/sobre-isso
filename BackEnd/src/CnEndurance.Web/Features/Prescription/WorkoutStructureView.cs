using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Domain.Zones;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Zones;

namespace CnEndurance.Web.Features.Prescription;

/// <summary>Passo pronto para exibir (textos já convertidos para o atleta e a unidade de quem vê).</summary>
public sealed record PassoView(
    TipoPasso Tipo,
    string Rotulo,
    string Icone,
    string? Duracao,
    string? Alvo,
    // Classe CSS da zona ("cn-zone-z4") quando o alvo é zona (pace, potência ou FC).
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
    bool ParaAtleta,
    // Ciclismo no rolo (EstruturaTreino.Indoor).
    bool Indoor = false,
    // Há alvo de potência (zona ou %FTP) e o atleta não tem FTP → "Cadastre o FTP para ver os watts".
    bool AvisoSemFtp = false,
    // Há zona de FC e o atleta não tem a FC que o método pede → mostrar aviso.
    bool AvisoSemFc = false)
{
    public bool Vazia => Passos.Count == 0 && string.IsNullOrWhiteSpace(Observacoes);
}

/// <summary>
/// Monta a visualização de uma estrutura de treino (§4.6) — puro, sem banco. Zonas são resolvidas aqui,
/// na exibição, com as referências ATUAIS do atleta (§4.7 b). Para carregar zonas/modelo do banco use
/// <see cref="IWorkoutStructureViewService"/>.
/// </summary>
public static class WorkoutStructureRenderer
{
    /// <param name="zonas">Referências do atleta (null = sem cadastro ou visualização genérica).</param>
    /// <param name="modeloTreinador">Modelo do treinador que prescreveu (null = padrão).</param>
    /// <param name="unidade">Unidade de quem está vendo.</param>
    /// <param name="paraAtleta">false = catálogo/visualização genérica (sem aviso de zonas).</param>
    /// <param name="modalidade">Em Fortalecimento, exercício vira linha de planilha e repetição vira "N voltas"; em Ciclismo, zona é de potência (W).</param>
    public static EstruturaView Montar(EstruturaTreino estrutura, AthleteZones? zonas, ModeloZonas? modeloTreinador, UnidadeDistancia unidade,
        bool paraAtleta = true, Modalidade modalidade = Modalidade.Corrida)
    {
        var alvos = new HashSet<TipoAlvo>();
        var passos = estrutura.Passos.Select(p => Passo(p, zonas, modeloTreinador, unidade, modalidade, alvos)).ToList();
        var ciclismo = modalidade == Modalidade.Ciclismo;
        var semReferencias = zonas is null
            || (zonas.PaceLimiarSegKm is null && zonas.FcLimiar is null && zonas.FcMax is null);
        return new EstruturaView(
            passos,
            estrutura.Observacoes,
            WorkoutEstimator.Estimar(estrutura, paraAtleta ? zonas : null, modeloTreinador, modalidade),
            unidade,
            AvisoSemZonas: paraAtleta && !ciclismo && alvos.Contains(TipoAlvo.Zona) && semReferencias,
            ParaAtleta: paraAtleta,
            Indoor: estrutura.Indoor == true,
            AvisoSemFtp: paraAtleta && zonas?.FtpWatts is null
                && (alvos.Contains(TipoAlvo.Potencia) || ciclismo && alvos.Contains(TipoAlvo.Zona)),
            AvisoSemFc: paraAtleta && alvos.Contains(TipoAlvo.ZonaFc) && !TemFc(zonas));
    }

    /// <summary>O atleta tem a FC que o método dele exige (mesma regra do ZoneResolver).</summary>
    private static bool TemFc(AthleteZones? zonas) => zonas is not null && zonas.MetodoFc switch
    {
        MetodoFc.PercentualMax => zonas.FcMax is not null,
        MetodoFc.Karvonen => zonas.FcMax is not null && zonas.FcRepouso is not null,
        _ => zonas.FcLimiar is not null,
    };

    private static PassoView Passo(PassoTreino p, AthleteZones? zonas, ModeloZonas? modelo, UnidadeDistancia unidade, Modalidade modalidade,
        HashSet<TipoAlvo> alvos)
    {
        if (p.Tipo == TipoPasso.Repeticao)
        {
            var filhos = new List<PassoView>();
            foreach (var f in p.Passos ?? []) filhos.Add(Passo(f, zonas, modelo, unidade, modalidade, alvos));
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
            alvos.Add(a.Tipo);
            if (a.Tipo is TipoAlvo.Zona or TipoAlvo.ZonaFc && !string.IsNullOrWhiteSpace(a.Valor))
            {
                zonaCodigo = a.Valor;
                zonaCss = ZonasModalidade.Css(a.Valor);
            }
            alvo = TextoAlvo(a, zonas, modelo, unidade, modalidade);
        }
        if ((p.CadenciaMin ?? p.CadenciaMax) is int cadMin)
        {
            var cadencia = UnitFormatter.FormatarCadencia(cadMin, p.CadenciaMax ?? cadMin);
            alvo = alvo is null ? cadencia : $"{alvo} · {cadencia}";
        }
        return new PassoView(p.Tipo, RotulosPasso.Tipo(p.Tipo, modalidade), RotulosPasso.Icone(p.Tipo, modalidade), TextoDuracao(p.Duracao, unidade),
            alvo, zonaCss, zonaCodigo, p.Observacao, null, []);
    }

    public static string? TextoDuracao(DuracaoPasso? d, UnidadeDistancia unidade) => d switch
    {
        { Tipo: TipoDuracao.Tempo, Valor: int s } => UnitFormatter.FormatarDuracao(s),
        { Tipo: TipoDuracao.Distancia, Valor: int m } => UnitFormatter.FormatarDistanciaPasso(m, unidade),
        { Tipo: TipoDuracao.Livre } => "Livre",
        _ => null,
    };

    /// <summary>Texto do alvo: zona → "Z4 · 4:27–4:44/km · 160–168 bpm" (ou só "Z4" sem referências); pace/FC/RPE fixos.
    /// Ciclismo: zona de potência "Z4 · 228–263 W" (sem FTP, "Z4 · 91–105% FTP"), % do FTP "88–94% FTP · 220–235 W" e
    /// zona de FC "Z2 · 114–137 bpm". Não inclui a cadência, que é do passo.</summary>
    public static string? TextoAlvo(AlvoPasso a, AthleteZones? zonas, ModeloZonas? modelo, UnidadeDistancia unidade,
        Modalidade modalidade = Modalidade.Corrida) => a.Tipo switch
    {
        TipoAlvo.Zona when !string.IsNullOrWhiteSpace(a.Valor) =>
            ZoneResolver.Resolver(a.Valor, zonas, modelo, unidade, modalidade,
                modalidade == Modalidade.Ciclismo ? BaseZona.Potencia : BaseZona.Completa)?.Texto ?? a.Valor,
        TipoAlvo.ZonaFc when !string.IsNullOrWhiteSpace(a.Valor) => TextoZonaFc(a.Valor, zonas, modelo, unidade, modalidade),
        TipoAlvo.Potencia when (a.Min ?? a.Max) is int min => TextoPotencia(min, a.Max ?? min, zonas?.FtpWatts),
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

    /// <summary>Sem FC cadastrada mostra "Z2 · zona de FC", para não ser lida como zona de potência.</summary>
    private static string TextoZonaFc(string valor, AthleteZones? zonas, ModeloZonas? modelo, UnidadeDistancia unidade, Modalidade modalidade) =>
        ZoneResolver.Resolver(valor, zonas, modelo, unidade, modalidade, BaseZona.Fc) is { } z && (z.FcMin ?? z.FcMax) is not null
            ? z.Texto
            : $"{valor} · zona de FC";

    private static string TextoPotencia(int minPct, int maxPct, int? ftp)
    {
        var pct = UnitFormatter.FormatarFaixaPotenciaPct(minPct, maxPct);
        return ftp is int w and > 0
            ? $"{pct} · {UnitFormatter.FormatarFaixaPotencia(UnitFormatter.WattsDoFtp(w, minPct), UnitFormatter.WattsDoFtp(w, maxPct))}"
            : pct;
    }

    private static string? Faixa(int? min, int? max, string sufixo) => (min, max) switch
    {
        (int x, int y) when x != y => $"{x}–{y}{sufixo}",
        (int x, _) => $"{x}{sufixo}",
        (null, int y) => $"{y}{sufixo}",
        _ => null,
    };
}
