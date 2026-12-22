using System.Text.RegularExpressions;
using CnEndurance.Web.Domain;

namespace CnEndurance.Web.Features.Catalog;

/// <summary>Regras da estrutura do treino (§4.6). Puro, sem banco. Mensagens citam a posição ("Passo 2.1").</summary>
public static partial class EstruturaValidator
{
    public const int MaxPassos = 100;
    /// <summary>Repetição dentro de repetição é permitida (ex.: 3 séries de 4×400 m); mais fundo que isso, não.</summary>
    public const int MaxNivelRepeticao = 2;
    public const int MaxVezes = 99;
    public const int MaxDuracaoSeg = 24 * 3600;
    public const int MaxDistanciaM = 300_000;

    // Fortalecimento (docs/PLANO-FORTALECIMENTO.md §3).
    public const int MaxNomeExercicio = 120;
    public const int MaxSeries = 20;
    public const int MaxRepeticoes = 100;
    public const int MaxTempoExercicioSeg = 3600;
    public const int MaxDescansoSeg = 15 * 60;
    public const int MaxCargaKg = 500;

    public static IReadOnlyList<string> Validar(EstruturaTreino estrutura, Modalidade modalidade = Modalidade.Corrida)
    {
        var erros = new List<string>();
        var total = 0;
        Validar(estrutura.Passos, "", 1, modalidade, erros, ref total);
        if (total > MaxPassos) erros.Add($"Treino com passos demais (máximo {MaxPassos}).");
        if (estrutura.Observacoes?.Length > 2000) erros.Add("Observações muito longas (máximo 2000 caracteres).");
        return erros;
    }

    private static void Validar(List<PassoTreino> passos, string prefixo, int nivel, Modalidade modalidade, List<string> erros, ref int total)
    {
        for (var i = 0; i < passos.Count; i++)
        {
            total++;
            var p = passos[i];
            var pos = $"Passo {prefixo}{i + 1}";
            if (p.Observacao?.Length > 500) erros.Add($"{pos}: observação muito longa.");

            if (p.Tipo == TipoPasso.Repeticao)
            {
                if (nivel > MaxNivelRepeticao) erros.Add($"{pos}: no máximo {MaxNivelRepeticao} níveis de repetição.");
                if (p.Vezes is not (>= 1 and <= MaxVezes)) erros.Add($"{pos}: informe quantas vezes repetir (1 a {MaxVezes}).");
                if (p.Passos is not { Count: > 0 }) erros.Add($"{pos}: a repetição precisa de pelo menos um passo.");
                else Validar(p.Passos, $"{prefixo}{i + 1}.", nivel + 1, modalidade, erros, ref total);
                continue;
            }

            if (p.Passos is { Count: > 0 }) erros.Add($"{pos}: só repetições têm sub-passos.");
            ValidarDuracao(p.Duracao, pos, erros);
            ValidarAlvo(p.Alvo, pos, modalidade, erros);
            ValidarCadencia(p, pos, modalidade, erros);
            if (modalidade == Modalidade.Fortalecimento) ValidarFortalecimento(p, pos, erros);
            else if (p.Exercicio is not null) erros.Add($"{pos}: séries e carga só valem em treinos de fortalecimento.");
        }
    }

    /// <summary>Em fortalecimento não há distância nem zona/pace/FC; o passo Exercício precisa do detalhe.</summary>
    private static void ValidarFortalecimento(PassoTreino p, string pos, List<string> erros)
    {
        if (p.Duracao is { Tipo: TipoDuracao.Distancia }) erros.Add($"{pos}: distância não se aplica a fortalecimento.");
        if (p.Alvo is { Tipo: TipoAlvo.Zona or TipoAlvo.Pace or TipoAlvo.Fc })
            erros.Add($"{pos}: zona, pace e FC não se aplicam a fortalecimento.");
        if (p.Tipo != TipoPasso.Exercicio)
        {
            if (p.Exercicio is not null) erros.Add($"{pos}: séries e carga só valem em passos de exercício.");
            return;
        }
        if (p.Exercicio is not { } e) { erros.Add($"{pos}: informe o exercício."); return; }
        ValidarExercicio(e, pos, erros);
    }

    public static void ValidarExercicio(ExercicioPrescrito e, string pos, List<string> erros)
    {
        if (string.IsNullOrWhiteSpace(e.Nome)) erros.Add($"{pos}: informe o nome do exercício.");
        else if (e.Nome.Length > MaxNomeExercicio) erros.Add($"{pos}: nome do exercício muito longo (máximo {MaxNomeExercicio} caracteres).");
        if (e.Series is < 1 or > MaxSeries) erros.Add($"{pos}: séries de 1 a {MaxSeries}.");

        var porReps = e.RepeticoesMin is not null || e.RepeticoesMax is not null;
        var porTempo = e.TempoSeg is not null;
        if (porReps == porTempo) erros.Add($"{pos}: informe repetições ou tempo (um dos dois).");
        if (porReps)
        {
            int a = e.RepeticoesMin ?? e.RepeticoesMax!.Value, b = e.RepeticoesMax ?? a;
            if (a is < 1 or > MaxRepeticoes || b is < 1 or > MaxRepeticoes) erros.Add($"{pos}: repetições de 1 a {MaxRepeticoes}.");
            else if (a > b) erros.Add($"{pos}: nas repetições o mínimo não pode passar do máximo.");
        }
        if (e.TempoSeg is int t && t is < 1 or > MaxTempoExercicioSeg) erros.Add($"{pos}: tempo do exercício inválido (até 60:00).");
        if (e.DescansoSeg is int d && d is < 0 or > MaxDescansoSeg) erros.Add($"{pos}: descanso entre séries de até 15:00.");
        if (e.Cadencia?.Length > 20) erros.Add($"{pos}: cadência muito longa (ex.: 3-1-1-0).");
        if (e.Carga is { } c) ValidarCarga(c, pos, erros);
    }

    private static void ValidarCarga(CargaPrescrita c, string pos, List<string> erros)
    {
        (decimal Piso, decimal Teto, string Nome)? faixa = c.Tipo switch
        {
            TipoCarga.Kg => (0, MaxCargaKg, "carga em kg"),
            TipoCarga.PercentualRm => (1, 110, "% do RM"),
            TipoCarga.Rpe => (1, 10, "RPE"),
            TipoCarga.Rir => (0, 10, "RIR"),
            _ => null,
        };
        if (faixa is not { } f) return;
        var (piso, teto, nome) = f;
        if (c.Min is null && c.Max is null) { erros.Add($"{pos}: informe o valor de {nome}."); return; }
        if (c.Min is decimal x && (x < piso || x > teto) || c.Max is decimal y && (y < piso || y > teto))
            erros.Add($"{pos}: {nome} fora do esperado ({piso} a {teto}).");
        else if (c.Min is decimal mn && c.Max is decimal mx && mn > mx)
            erros.Add($"{pos}: na {nome} o mínimo não pode passar do máximo.");
    }

    private static void ValidarDuracao(DuracaoPasso? d, string pos, List<string> erros)
    {
        if (d is null || d.Tipo == TipoDuracao.Livre) return;
        switch (d.Tipo)
        {
            case TipoDuracao.Tempo when d.Valor is not (> 0 and <= MaxDuracaoSeg):
                erros.Add($"{pos}: informe um tempo válido (ex.: 10:00).");
                break;
            case TipoDuracao.Distancia when d.Valor is not (> 0 and <= MaxDistanciaM):
                erros.Add($"{pos}: informe uma distância válida (ex.: 800 m).");
                break;
        }
    }

    private static void ValidarAlvo(AlvoPasso? a, string pos, Modalidade modalidade, List<string> erros)
    {
        if (a is null) return;
        if (!ModalidadeInfo.AlvosPermitidos(modalidade).Contains(a.Tipo))
        {
            erros.Add(a.Tipo switch
            {
                TipoAlvo.Pace => $"{pos}: pace não se aplica ao ciclismo (use potência, FC ou RPE).",
                TipoAlvo.Potencia or TipoAlvo.ZonaFc => $"{pos}: potência (%FTP) e zona de FC só valem em treinos de ciclismo.",
                _ => $"{pos}: tipo de alvo ainda não disponível.",
            });
            return;
        }
        switch (a.Tipo)
        {
            case TipoAlvo.Livre:
                return;
            case TipoAlvo.Zona:
                if (!ZonaValida(a.Valor, modalidade))
                    erros.Add($"{pos}: zona inválida (use Z1…Z{ModalidadeInfo.ZonaMaxima(modalidade)} ou uma faixa como Z1-Z2).");
                return;
            case TipoAlvo.ZonaFc:
                if (!ZonaFcValida(a.Valor))
                    erros.Add($"{pos}: zona de FC inválida (use Z1…Z{ModalidadeInfo.ZonaFcMaxima} ou uma faixa como Z1-Z2).");
                return;
            case TipoAlvo.Potencia:
                if (a.Min is null && a.Max is null) erros.Add($"{pos}: informe a potência alvo (% do FTP).");
                else FaixaComLimites(a.Min, a.Max, ModalidadeInfo.PotenciaPctMin, ModalidadeInfo.PotenciaPctMax, "potência", "% do FTP", pos, erros);
                return;
            case TipoAlvo.Pace:
                Faixa(a, 60, 1200, "pace", pos, erros);
                return;
            case TipoAlvo.Fc:
                Faixa(a, 30, 250, "FC", pos, erros);
                return;
            case TipoAlvo.Rpe:
                Faixa(a, 0, 10, "RPE", pos, erros);
                return;
            default:
                erros.Add($"{pos}: tipo de alvo ainda não disponível.");
                return;
        }
    }

    /// <summary>Cadência (rpm) é opcional e só existe no ciclismo.</summary>
    private static void ValidarCadencia(PassoTreino p, string pos, Modalidade modalidade, List<string> erros)
    {
        if (p.CadenciaMin is null && p.CadenciaMax is null) return;
        if (modalidade != Modalidade.Ciclismo) { erros.Add($"{pos}: cadência em rpm só vale em treinos de ciclismo."); return; }
        FaixaComLimites(p.CadenciaMin, p.CadenciaMax, ModalidadeInfo.CadenciaMin, ModalidadeInfo.CadenciaMax, "cadência", "rpm", pos, erros);
    }

    private static void FaixaComLimites(int? min, int? max, int piso, int teto, string nome, string unidade, string pos, List<string> erros)
    {
        if (min is int x && (x < piso || x > teto) || max is int y && (y < piso || y > teto))
            erros.Add($"{pos}: {nome} fora do esperado ({piso} a {teto} {unidade}).");
        else if (min is int mn && max is int mx && mn > mx)
            erros.Add($"{pos}: na {nome} o mínimo não pode passar do máximo.");
    }

    private static void Faixa(AlvoPasso a, int piso, int teto, string nome, string pos, List<string> erros)
    {
        if (a.Min is null && a.Max is null) { erros.Add($"{pos}: informe o {nome} alvo."); return; }
        if (a.Min is int x && (x < piso || x > teto) || a.Max is int y && (y < piso || y > teto))
            erros.Add($"{pos}: {nome} fora do esperado.");
        else if (a.Min is int mn && a.Max is int mx && mn > mx)
            erros.Add($"{pos}: no {nome} o mínimo não pode passar do máximo.");
    }

    /// <summary>"Z4" ou faixa crescente "Z1-Z2", até a maior zona da modalidade (Z7 no ciclismo, Z5 nas demais).</summary>
    public static bool ZonaValida(string? valor, Modalidade modalidade = Modalidade.Corrida) =>
        ZonaAte(valor, ModalidadeInfo.ZonaMaxima(modalidade));

    /// <summary>Zona de FC (alvo <see cref="TipoAlvo.ZonaFc"/>): "Z2" ou faixa crescente, até Z5.</summary>
    public static bool ZonaFcValida(string? valor) => ZonaAte(valor, ModalidadeInfo.ZonaFcMaxima);

    private static bool ZonaAte(string? valor, int maxima)
    {
        if (string.IsNullOrWhiteSpace(valor)) return false;
        var m = ZonaRegex().Match(valor.Trim());
        if (!m.Success) return false;
        var de = int.Parse(m.Groups[1].Value);
        var ate = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : de;
        return ate <= maxima && (!m.Groups[2].Success || de < ate);
    }

    [GeneratedRegex(@"^[Zz]([1-9])(?:\s*-\s*[Zz]([1-9]))?$")]
    private static partial Regex ZonaRegex();
}
