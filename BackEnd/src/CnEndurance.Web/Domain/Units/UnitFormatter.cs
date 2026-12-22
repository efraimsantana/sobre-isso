using System.Globalization;

namespace CnEndurance.Web.Domain.Units;

/// <summary>
/// Formatação e leitura centralizadas de unidades (§4.7 e). O banco é sempre métrico:
/// metros, segundos e segundos por km. Toda tela, gráfico e o ZoneResolver passam por aqui.
/// </summary>
public static class UnitFormatter
{
    public const double MetrosPorMilha = 1609.344;
    public const double MetrosPorJarda = 0.9144;

    /// <summary>Distâncias abaixo deste valor em passos de treino ficam em metros nas duas unidades (convenção de pista).</summary>
    public const int LimiteMetrosPista = 1000;

    public static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

    public static string Sufixo(UnidadeDistancia unidade) => unidade == UnidadeDistancia.Milha ? "mi" : "km";

    // ---------- Distância ----------

    public static double MetrosParaUnidade(double metros, UnidadeDistancia unidade) =>
        unidade == UnidadeDistancia.Milha ? metros / MetrosPorMilha : metros / 1000.0;

    public static int UnidadeParaMetros(double valor, UnidadeDistancia unidade) =>
        (int)Math.Round(unidade == UnidadeDistancia.Milha ? valor * MetrosPorMilha : valor * 1000.0, MidpointRounding.AwayFromZero);

    /// <summary>
    /// "8,0 km" / "4,97 mi". Em km usa uma casa, ou duas quando a dezena de metros importa
    /// ("7,25 km", não "7,2 km"; "21,1 km" continua com uma).
    /// </summary>
    public static string FormatarDistancia(int metros, UnidadeDistancia unidade, int? casas = null)
    {
        var casasDecimais = casas ?? (unidade == UnidadeDistancia.Milha ? 2
            : Math.Round(metros / 10.0, MidpointRounding.AwayFromZero) % 10 == 0 ? 1 : 2);
        var valor = MetrosParaUnidade(metros, unidade);
        return valor.ToString("N" + casasDecimais, Cultura) + " " + Sufixo(unidade);
    }

    /// <summary>
    /// Progresso de volume "24/40 km" / "3,5/8 km" (até uma casa, sem zero à direita), na unidade de quem vê.
    /// </summary>
    public static string FormatarDistanciaParcial(int feitoM, int totalM, UnidadeDistancia unidade) =>
        MetrosParaUnidade(feitoM, unidade).ToString("0.#", Cultura) + "/" +
        MetrosParaUnidade(totalM, unidade).ToString("0.#", Cultura) + " " + Sufixo(unidade);

    /// <summary>Distância de um passo de treino: abaixo de 1000 m fica em metros ("800 m"), senão como <see cref="FormatarDistancia"/>.</summary>
    public static string FormatarDistanciaPasso(int metros, UnidadeDistancia unidade) =>
        metros < LimiteMetrosPista ? $"{metros} m" : FormatarDistancia(metros, unidade);

    /// <summary>Lê "5", "5,5", "5.5", "800 m", "10 km", "3 mi" (sem sufixo = unidade do usuário).</summary>
    public static bool TryParseDistancia(string? texto, UnidadeDistancia unidade, out int metros)
    {
        metros = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var t = texto.Trim().ToLowerInvariant().Replace(" ", "");
        var unidadeLida = unidade;
        var emMetros = false;
        if (t.EndsWith("km")) { t = t[..^2]; unidadeLida = UnidadeDistancia.Km; }
        else if (t.EndsWith("mi")) { t = t[..^2]; unidadeLida = UnidadeDistancia.Milha; }
        else if (t.EndsWith('m')) { t = t[..^1]; emMetros = true; }

        if (!TryParseNumero(t, out var valor) || valor < 0) return false;
        metros = emMetros ? (int)Math.Round(valor, MidpointRounding.AwayFromZero) : UnidadeParaMetros(valor, unidadeLida);
        return true;
    }

    // ---------- Duração ----------

    /// <summary>"45:00", "1:05:30".</summary>
    public static string FormatarDuracao(int segundos)
    {
        if (segundos < 0) segundos = 0;
        var ts = TimeSpan.FromSeconds(segundos);
        return ts.TotalHours >= 1
            ? $"{(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}"
            : $"{ts.Minutes}:{ts.Seconds:00}";
    }

    /// <summary>Lê "45" (minutos), "45:00" (mm:ss) ou "1:05:30" (h:mm:ss).</summary>
    public static bool TryParseDuracao(string? texto, out int segundos)
    {
        segundos = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var partes = texto.Trim().Split(':');
        var nums = new int[partes.Length];
        for (var i = 0; i < partes.Length; i++)
            if (!int.TryParse(partes[i], NumberStyles.None, CultureInfo.InvariantCulture, out nums[i])) return false;

        switch (nums.Length)
        {
            case 1: segundos = nums[0] * 60; return true;
            case 2 when nums[1] < 60: segundos = nums[0] * 60 + nums[1]; return true;
            case 3 when nums[1] < 60 && nums[2] < 60: segundos = nums[0] * 3600 + nums[1] * 60 + nums[2]; return true;
            default: return false;
        }
    }

    // ---------- Pace (corrida) ----------

    /// <summary>Converte s/km para segundos por unidade (km ou milha), arredondado ao segundo.</summary>
    public static int PaceParaUnidade(int segPorKm, UnidadeDistancia unidade) =>
        unidade == UnidadeDistancia.Milha
            ? (int)Math.Round(segPorKm * MetrosPorMilha / 1000.0, MidpointRounding.AwayFromZero)
            : segPorKm;

    public static int PaceParaSegKm(int segPorUnidade, UnidadeDistancia unidade) =>
        unidade == UnidadeDistancia.Milha
            ? (int)Math.Round(segPorUnidade * 1000.0 / MetrosPorMilha, MidpointRounding.AwayFromZero)
            : segPorUnidade;

    /// <summary>"4:00" (sem sufixo).</summary>
    public static string FormatarMinSeg(int segundos) => $"{segundos / 60}:{segundos % 60:00}";

    /// <summary>"4:00/km" ⇄ "6:26/mi".</summary>
    public static string FormatarPace(int segPorKm, UnidadeDistancia unidade, bool comSufixo = true)
    {
        var valor = FormatarMinSeg(PaceParaUnidade(segPorKm, unidade));
        return comSufixo ? $"{valor}/{Sufixo(unidade)}" : valor;
    }

    /// <summary>"4:35–4:50/km". Ordena do mais rápido para o mais lento.</summary>
    public static string FormatarFaixaPace(int segKmA, int segKmB, UnidadeDistancia unidade)
    {
        var (rapido, lento) = segKmA <= segKmB ? (segKmA, segKmB) : (segKmB, segKmA);
        return $"{FormatarPace(rapido, unidade, false)}–{FormatarPace(lento, unidade)}";
    }

    /// <summary>Lê "4:35" (ou "4.35", "4,35", "435") ou "4:35/km" / "6:26/mi" na unidade do usuário e devolve s/km.</summary>
    public static bool TryParsePace(string? texto, UnidadeDistancia unidade, out int segPorKm)
    {
        segPorKm = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var t = texto.Trim().ToLowerInvariant().Replace(" ", "");
        if (t.EndsWith("/km")) { t = t[..^3]; unidade = UnidadeDistancia.Km; }
        else if (t.EndsWith("/mi")) { t = t[..^3]; unidade = UnidadeDistancia.Milha; }

        // Teclado numérico do celular não tem ":": aceita "4.30", "4,30" e só dígitos ("430" → 4:30).
        t = t.Replace('.', ':').Replace(',', ':');
        if (t.Length is 3 or 4 && t.All(char.IsAsciiDigit)) t = t[..^2] + ":" + t[^2..];

        var partes = t.Split(':');
        if (partes.Length != 2
            || !int.TryParse(partes[0], NumberStyles.None, CultureInfo.InvariantCulture, out var min)
            || !int.TryParse(partes[1], NumberStyles.None, CultureInfo.InvariantCulture, out var seg)
            || seg >= 60 || partes[1].Length != 2)
            return false;

        var total = min * 60 + seg;
        if (total <= 0) return false;
        segPorKm = PaceParaSegKm(total, unidade);
        return true;
    }

    /// <summary>Pace médio em s/km a partir de distância e duração.</summary>
    public static int? CalcularPaceSegKm(int? metros, int? segundos) =>
        metros is > 0 && segundos is > 0
            ? (int)Math.Round(segundos.Value * 1000.0 / metros.Value, MidpointRounding.AwayFromZero)
            : null;

    // ---------- Outras modalidades (Fases 8–9) ----------

    /// <summary>Ciclismo: velocidade a partir de s/km → "32,5 km/h" / "20,2 mph".</summary>
    public static string FormatarVelocidade(int segPorKm, UnidadeDistancia unidade)
    {
        if (segPorKm <= 0) return "–";
        var kmh = 3600.0 / segPorKm;
        return unidade == UnidadeDistancia.Milha
            ? (kmh * 1000 / MetrosPorMilha).ToString("N1", Cultura) + " mph"
            : kmh.ToString("N1", Cultura) + " km/h";
    }

    /// <summary>Ciclismo: potência "235 W".</summary>
    public static string FormatarPotencia(int watts) => $"{watts} W";

    /// <summary>Ciclismo: faixa de potência em watts "220–235 W" (valor único quando min == max).</summary>
    public static string FormatarFaixaPotencia(int minW, int maxW) =>
        minW == maxW ? FormatarPotencia(minW) : $"{Math.Min(minW, maxW)}–{Math.Max(minW, maxW)} W";

    /// <summary>Ciclismo: alvo em % do FTP "88–94% FTP" / "100% FTP".</summary>
    public static string FormatarFaixaPotenciaPct(int minPct, int maxPct) =>
        minPct == maxPct ? $"{minPct}% FTP" : $"{Math.Min(minPct, maxPct)}–{Math.Max(minPct, maxPct)}% FTP";

    /// <summary>Watts a partir de % do FTP, arredondado.</summary>
    public static int WattsDoFtp(int ftpWatts, decimal pct) =>
        (int)Math.Round(ftpWatts * pct / 100m, MidpointRounding.AwayFromZero);

    /// <summary>Ciclismo: cadência "85–95 rpm" / "90 rpm".</summary>
    public static string FormatarCadencia(int min, int max) =>
        min == max ? $"{min} rpm" : $"{Math.Min(min, max)}–{Math.Max(min, max)} rpm";

    public const double PesPorMetro = 3.28084;

    /// <summary>Ganho de elevação: "850 m" (km) / "2.789 ft" (milha). Banco em metros.</summary>
    public static string FormatarElevacao(int metros, UnidadeDistancia unidade) =>
        unidade == UnidadeDistancia.Milha
            ? Math.Round(metros * PesPorMetro, MidpointRounding.AwayFromZero).ToString("N0", Cultura) + " ft"
            : metros.ToString("N0", Cultura) + " m";

    /// <summary>Valor da elevação na unidade do usuário (m ou ft), para preencher campo de formulário.</summary>
    public static int ElevacaoParaUnidade(int metros, UnidadeDistancia unidade) =>
        unidade == UnidadeDistancia.Milha ? (int)Math.Round(metros * PesPorMetro, MidpointRounding.AwayFromZero) : metros;

    public static string SufixoElevacao(UnidadeDistancia unidade) => unidade == UnidadeDistancia.Milha ? "ft" : "m";

    /// <summary>Lê "850", "850 m", "2789 ft" (sem sufixo = unidade do usuário: m ou ft) → metros.</summary>
    public static bool TryParseElevacao(string? texto, UnidadeDistancia unidade, out int metros)
    {
        metros = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var t = texto.Trim().ToLowerInvariant().Replace(" ", "");
        var emPes = unidade == UnidadeDistancia.Milha;
        if (t.EndsWith("ft")) { t = t[..^2]; emPes = true; }
        else if (t.EndsWith('m')) { t = t[..^1]; emPes = false; }
        // "2.789" = separador de milhar (pt-BR); "850,5" / "850.5" = decimal, arredondado.
        if (System.Text.RegularExpressions.Regex.IsMatch(t, @"^\d{1,3}(\.\d{3})+$")) t = t.Replace(".", "");
        if (!TryParseNumero(t, out var v) || v < 0) return false;
        metros = (int)Math.Round(emPes ? v / PesPorMetro : v, MidpointRounding.AwayFromZero);
        return true;
    }

    /// <summary>Natação: pace por 100 m (ou 100 jardas quando a unidade é milha) → "1:50/100 m".</summary>
    public static string FormatarPace100(int segPor100m, UnidadeDistancia unidade) =>
        unidade == UnidadeDistancia.Milha
            ? $"{FormatarMinSeg((int)Math.Round(segPor100m * MetrosPorJarda, MidpointRounding.AwayFromZero))}/100 jd"
            : $"{FormatarMinSeg(segPor100m)}/100 m";

    /// <summary>Ritmo conforme a modalidade: pace (corrida), velocidade (ciclismo), pace/100 m (natação).</summary>
    public static string FormatarRitmo(Modalidade modalidade, int segPorKm, UnidadeDistancia unidade) => modalidade switch
    {
        Modalidade.Ciclismo => FormatarVelocidade(segPorKm, unidade),
        Modalidade.Natacao => FormatarPace100((int)Math.Round(segPorKm / 10.0, MidpointRounding.AwayFromZero), unidade),
        _ => FormatarPace(segPorKm, unidade),
    };

    // ---------- Fortalecimento (carga sempre em kg, para todos) ----------

    /// <summary>Valor de carga: "60", "62,5", "62.5 kg" (kg) ou "75%" (% do RM) → decimal.</summary>
    public static bool TryParseValorCarga(string? texto, out decimal kg)
    {
        kg = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var t = texto.Trim().ToLowerInvariant().Replace(" ", "");
        if (t.EndsWith("kg")) t = t[..^2];
        t = t.TrimEnd('%');
        if (!decimal.TryParse(t.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) || v < 0) return false;
        kg = Math.Round(v, 2, MidpointRounding.AwayFromZero);
        return true;
    }

    /// <summary>"60", "62,5" (sem zeros à direita).</summary>
    public static string FormatarNumero(decimal valor) => valor.ToString("0.##", Cultura);

    /// <summary>"60 kg", "60–70 kg", "75% RM", "RPE 8", "RIR 2", "peso corporal"; null quando livre/sem carga.</summary>
    public static string? FormatarCarga(CargaPrescrita? carga)
    {
        if (carga is null) return null;
        string? Faixa() => (carga.Min ?? carga.Max, carga.Max ?? carga.Min) switch
        {
            (decimal a, decimal b) when a == b => FormatarNumero(a),
            (decimal a, decimal b) => $"{FormatarNumero(Math.Min(a, b))}–{FormatarNumero(Math.Max(a, b))}",
            _ => null,
        };
        return carga.Tipo switch
        {
            TipoCarga.Kg => Faixa() is { } f ? $"{f} kg" : null,
            TipoCarga.PercentualRm => Faixa() is { } f ? $"{f}% RM" : null,
            TipoCarga.Rpe => Faixa() is { } f ? $"RPE {f}" : null,
            TipoCarga.Rir => Faixa() is { } f ? $"RIR {f}" : null,
            TipoCarga.PesoCorporal => "peso corporal",
            _ => null,
        };
    }

    /// <summary>"10" ou "8–12".</summary>
    public static string FormatarRepeticoes(int min, int max) => min == max ? $"{min}" : $"{Math.Min(min, max)}–{Math.Max(min, max)}";

    /// <summary>Lê "10", "8-12", "8–12", "8 a 12".</summary>
    public static bool TryParseRepeticoes(string? texto, out int min, out int max)
    {
        min = max = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var partes = texto.Trim().ToLowerInvariant().Replace('–', '-').Replace(" a ", "-").Replace(" ", "").Split('-');
        if (partes.Length is < 1 or > 2) return false;
        if (!int.TryParse(partes[0], NumberStyles.None, CultureInfo.InvariantCulture, out min)) return false;
        if (partes.Length == 1) { max = min; return true; }
        if (!int.TryParse(partes[1], NumberStyles.None, CultureInfo.InvariantCulture, out max)) return false;
        if (min > max) (min, max) = (max, min);
        return true;
    }

    /// <summary>Tempo curto de exercício ou descanso: "45 s", "1:30".</summary>
    public static string FormatarTempoCurto(int segundos) => segundos < 60 ? $"{segundos} s" : FormatarDuracao(segundos);

    /// <summary>Lê "45" ou "45s" (segundos), "1:30" (min:seg) ou "2min".</summary>
    public static bool TryParseTempoCurto(string? texto, out int segundos)
    {
        segundos = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var t = texto.Trim().ToLowerInvariant().Replace(" ", "");
        if (t.EndsWith("min")) return TryParseDuracao(t[..^3], out segundos);
        if (t.Contains(':')) return TryParseDuracao(t, out segundos);
        if (t.EndsWith('s')) t = t[..^1];
        return int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out segundos);
    }

    /// <summary>Linha de planilha do exercício (sem o nome): "4 × 8–10 · 60 kg · desc. 1:30", "3 × 45 s cada lado".</summary>
    public static string FormatarExercicio(ExercicioPrescrito e)
    {
        var volume = (e.RepeticoesMin ?? e.RepeticoesMax, e.TempoSeg) switch
        {
            (int r, _) => FormatarRepeticoes(r, e.RepeticoesMax ?? r),
            (null, int t) => FormatarTempoCurto(t),
            _ => null,
        };
        var partes = new List<string>();
        var principal = volume is null ? $"{e.Series} {(e.Series == 1 ? "série" : "séries")}" : $"{e.Series} × {volume}";
        if (e.PorLado) principal += " cada lado";
        partes.Add(principal);
        if (FormatarCarga(e.Carga) is { } carga) partes.Add(carga);
        if (e.DescansoSeg is int d and > 0) partes.Add($"desc. {FormatarTempoCurto(d)}");
        if (!string.IsNullOrWhiteSpace(e.Cadencia)) partes.Add($"cadência {e.Cadencia}");
        return string.Join(" · ", partes);
    }

    private static bool TryParseNumero(string texto, out double valor) =>
        double.TryParse(texto.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor);
}
