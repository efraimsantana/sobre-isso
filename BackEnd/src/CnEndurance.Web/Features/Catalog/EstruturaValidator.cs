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

    public static IReadOnlyList<string> Validar(EstruturaTreino estrutura)
    {
        var erros = new List<string>();
        var total = 0;
        Validar(estrutura.Passos, "", 1, erros, ref total);
        if (total > MaxPassos) erros.Add($"Treino com passos demais (máximo {MaxPassos}).");
        if (estrutura.Observacoes?.Length > 2000) erros.Add("Observações muito longas (máximo 2000 caracteres).");
        return erros;
    }

    private static void Validar(List<PassoTreino> passos, string prefixo, int nivel, List<string> erros, ref int total)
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
                else Validar(p.Passos, $"{prefixo}{i + 1}.", nivel + 1, erros, ref total);
                continue;
            }

            if (p.Passos is { Count: > 0 }) erros.Add($"{pos}: só repetições têm sub-passos.");
            ValidarDuracao(p.Duracao, pos, erros);
            ValidarAlvo(p.Alvo, pos, erros);
        }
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

    private static void ValidarAlvo(AlvoPasso? a, string pos, List<string> erros)
    {
        if (a is null) return;
        switch (a.Tipo)
        {
            case TipoAlvo.Livre:
                return;
            case TipoAlvo.Zona:
                if (!ZonaValida(a.Valor)) erros.Add($"{pos}: zona inválida (use Z1…Z5 ou uma faixa como Z1-Z2).");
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

    private static void Faixa(AlvoPasso a, int piso, int teto, string nome, string pos, List<string> erros)
    {
        if (a.Min is null && a.Max is null) { erros.Add($"{pos}: informe o {nome} alvo."); return; }
        if (a.Min is int x && (x < piso || x > teto) || a.Max is int y && (y < piso || y > teto))
            erros.Add($"{pos}: {nome} fora do esperado.");
        else if (a.Min is int mn && a.Max is int mx && mn > mx)
            erros.Add($"{pos}: no {nome} o mínimo não pode passar do máximo.");
    }

    /// <summary>"Z4" ou faixa crescente "Z1-Z2".</summary>
    public static bool ZonaValida(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return false;
        var m = ZonaRegex().Match(valor.Trim());
        if (!m.Success) return false;
        return !m.Groups[2].Success || int.Parse(m.Groups[1].Value) < int.Parse(m.Groups[2].Value);
    }

    [GeneratedRegex(@"^[Zz]([1-9])(?:\s*-\s*[Zz]([1-9]))?$")]
    private static partial Regex ZonaRegex();
}
