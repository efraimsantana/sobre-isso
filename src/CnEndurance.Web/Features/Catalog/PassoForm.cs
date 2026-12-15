using System.Globalization;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;

namespace CnEndurance.Web.Features.Catalog;

/// <summary>
/// Passo do editor (htmx) com valores em texto na unidade de quem edita: tempo "10:00", distância "800 m" / "1,5"
/// (km ou mi), pace "4:30" (min/km ou min/mi). Convertido para o domínio (métrico) por <see cref="PassoFormMapper"/>.
/// </summary>
public class PassoForm
{
    public TipoPasso Tipo { get; set; } = TipoPasso.Corrida;
    public int? Vezes { get; set; }
    public TipoDuracao DuracaoTipo { get; set; } = TipoDuracao.Tempo;
    public string? DuracaoValor { get; set; }
    public TipoAlvo AlvoTipo { get; set; } = TipoAlvo.Livre;
    /// <summary>"Z2" ou "Z1-Z2".</summary>
    public string? Zona { get; set; }
    public string? AlvoMin { get; set; }
    public string? AlvoMax { get; set; }
    public string? Observacao { get; set; }
    public List<PassoForm> Passos { get; set; } = [];
}

/// <summary>Rótulos e ícones de passos, durações e alvos.</summary>
public static class RotulosPasso
{
    public static string Tipo(TipoPasso t) => t switch
    {
        TipoPasso.Aquecimento => "Aquecimento",
        TipoPasso.Corrida => "Corrida",
        TipoPasso.Tiro => "Tiro",
        TipoPasso.Recuperacao => "Recuperação",
        TipoPasso.Repeticao => "Repetição",
        TipoPasso.Desaquecimento => "Desaquecimento",
        TipoPasso.Descanso => "Descanso",
        TipoPasso.Exercicio => "Exercício",
        _ => "Outro",
    };

    public static string Icone(TipoPasso t) => t switch
    {
        TipoPasso.Aquecimento => "bi-thermometer-sun",
        TipoPasso.Tiro => "bi-lightning-charge",
        TipoPasso.Recuperacao => "bi-wind",
        TipoPasso.Repeticao => "bi-arrow-repeat",
        TipoPasso.Desaquecimento => "bi-thermometer-low",
        TipoPasso.Descanso => "bi-pause-circle",
        TipoPasso.Exercicio => "bi-heart-pulse",
        TipoPasso.Outro => "bi-three-dots",
        _ => "bi-person-walking",
    };

    public static string Duracao(TipoDuracao d) => d switch
    {
        TipoDuracao.Tempo => "Tempo",
        TipoDuracao.Distancia => "Distância",
        _ => "Livre",
    };

    public static string Alvo(TipoAlvo a) => a switch
    {
        TipoAlvo.Zona => "Zona",
        TipoAlvo.Pace => "Pace",
        TipoAlvo.Fc => "FC",
        TipoAlvo.Rpe => "RPE",
        _ => "Livre",
    };

    /// <summary>Tipos de passo oferecidos no editor (ordem do menu).</summary>
    public static readonly TipoPasso[] TiposEditor =
    [
        TipoPasso.Aquecimento, TipoPasso.Corrida, TipoPasso.Tiro, TipoPasso.Recuperacao, TipoPasso.Repeticao,
        TipoPasso.Desaquecimento, TipoPasso.Descanso, TipoPasso.Exercicio, TipoPasso.Outro,
    ];

    /// <summary>Alvos do MVP (corrida).</summary>
    public static readonly TipoAlvo[] AlvosMvp = [TipoAlvo.Zona, TipoAlvo.Pace, TipoAlvo.Fc, TipoAlvo.Rpe, TipoAlvo.Livre];
}

/// <summary>Conversão editor ⇄ domínio e operações do editor (adicionar, remover, mover). Puro.</summary>
public static class PassoFormMapper
{
    public static List<PassoForm> ParaForm(EstruturaTreino estrutura, UnidadeDistancia unidade) =>
        estrutura.Passos.Select(p => ParaForm(p, unidade)).ToList();

    public static PassoForm ParaForm(PassoTreino p, UnidadeDistancia unidade)
    {
        var f = new PassoForm { Tipo = p.Tipo, Vezes = p.Vezes, Observacao = p.Observacao };
        if (p.Tipo == TipoPasso.Repeticao)
        {
            f.Passos = (p.Passos ?? []).Select(x => ParaForm(x, unidade)).ToList();
            return f;
        }
        f.DuracaoTipo = p.Duracao?.Tipo ?? TipoDuracao.Livre;
        f.DuracaoValor = p.Duracao switch
        {
            { Tipo: TipoDuracao.Tempo, Valor: int s } => UnitFormatter.FormatarDuracao(s),
            { Tipo: TipoDuracao.Distancia, Valor: int m } => UnitFormatter.FormatarDistanciaPasso(m, unidade),
            _ => null,
        };
        var alvo = p.Alvo ?? new AlvoPasso { Tipo = TipoAlvo.Livre };
        f.AlvoTipo = alvo.Tipo;
        switch (alvo.Tipo)
        {
            case TipoAlvo.Zona:
                f.Zona = alvo.Valor;
                break;
            case TipoAlvo.Pace:
                f.AlvoMin = alvo.Min is int a ? UnitFormatter.FormatarPace(a, unidade, false) : null;
                f.AlvoMax = alvo.Max is int b ? UnitFormatter.FormatarPace(b, unidade, false) : null;
                break;
            case TipoAlvo.Fc or TipoAlvo.Rpe:
                f.AlvoMin = alvo.Min?.ToString(CultureInfo.InvariantCulture);
                f.AlvoMax = alvo.Max?.ToString(CultureInfo.InvariantCulture);
                break;
        }
        return f;
    }

    /// <summary>Converte o editor para o domínio. Erros de leitura vão em <paramref name="erros"/> com a posição do passo.</summary>
    public static EstruturaTreino ParaDominio(IEnumerable<PassoForm>? passos, string? observacoes, UnidadeDistancia unidade, List<string> erros) =>
        new()
        {
            Passos = Converter(passos ?? [], "", unidade, erros),
            Observacoes = string.IsNullOrWhiteSpace(observacoes) ? null : observacoes.Trim(),
        };

    private static List<PassoTreino> Converter(IEnumerable<PassoForm> passos, string prefixo, UnidadeDistancia unidade, List<string> erros)
    {
        var lista = new List<PassoTreino>();
        var i = 0;
        foreach (var f in passos)
        {
            i++;
            var pos = $"Passo {prefixo}{i}";
            var obs = string.IsNullOrWhiteSpace(f.Observacao) ? null : f.Observacao.Trim();
            if (f.Tipo == TipoPasso.Repeticao)
            {
                lista.Add(new PassoTreino
                {
                    Tipo = TipoPasso.Repeticao,
                    Vezes = f.Vezes,
                    Observacao = obs,
                    Passos = Converter(f.Passos, $"{prefixo}{i}.", unidade, erros),
                });
                continue;
            }
            lista.Add(new PassoTreino
            {
                Tipo = f.Tipo,
                Duracao = LerDuracao(f, pos, unidade, erros),
                Alvo = LerAlvo(f, pos, unidade, erros),
                Observacao = obs,
            });
        }
        return lista;
    }

    private static DuracaoPasso LerDuracao(PassoForm f, string pos, UnidadeDistancia unidade, List<string> erros)
    {
        switch (f.DuracaoTipo)
        {
            case TipoDuracao.Tempo:
                if (UnitFormatter.TryParseDuracao(f.DuracaoValor, out var s) && s > 0) return new() { Tipo = TipoDuracao.Tempo, Valor = s };
                erros.Add($"{pos}: tempo inválido. Use 10:00 (min:seg) ou 1:05:00.");
                return new() { Tipo = TipoDuracao.Tempo };
            case TipoDuracao.Distancia:
                if (UnitFormatter.TryParseDistancia(f.DuracaoValor, unidade, out var m) && m > 0) return new() { Tipo = TipoDuracao.Distancia, Valor = m };
                erros.Add($"{pos}: distância inválida. Ex.: 800 m, 1,5 ou 5 {UnitFormatter.Sufixo(unidade)}.");
                return new() { Tipo = TipoDuracao.Distancia };
            default:
                return new() { Tipo = TipoDuracao.Livre };
        }
    }

    private static AlvoPasso LerAlvo(PassoForm f, string pos, UnidadeDistancia unidade, List<string> erros)
    {
        switch (f.AlvoTipo)
        {
            case TipoAlvo.Zona:
                var zona = f.Zona?.Trim().ToUpperInvariant().Replace(" ", "");
                if (!EstruturaValidator.ZonaValida(zona)) erros.Add($"{pos}: escolha a zona.");
                return new() { Tipo = TipoAlvo.Zona, Valor = zona };
            case TipoAlvo.Pace:
            {
                int? a = null, b = null;
                if (!string.IsNullOrWhiteSpace(f.AlvoMin))
                {
                    if (UnitFormatter.TryParsePace(f.AlvoMin, unidade, out var x)) a = x;
                    else erros.Add($"{pos}: pace inválido. Use 4:30.");
                }
                if (!string.IsNullOrWhiteSpace(f.AlvoMax))
                {
                    if (UnitFormatter.TryParsePace(f.AlvoMax, unidade, out var y)) b = y;
                    else erros.Add($"{pos}: pace inválido. Use 4:45.");
                }
                // Min = lado rápido (menos s/km).
                if (a is int p1 && b is int p2 && p1 > p2) (a, b) = (b, a);
                return new() { Tipo = TipoAlvo.Pace, Min = a, Max = b };
            }
            case TipoAlvo.Fc or TipoAlvo.Rpe:
            {
                int? a = LerInteiro(f.AlvoMin), b = LerInteiro(f.AlvoMax);
                if ((!string.IsNullOrWhiteSpace(f.AlvoMin) && a is null) || (!string.IsNullOrWhiteSpace(f.AlvoMax) && b is null))
                    erros.Add($"{pos}: use números inteiros no alvo de {RotulosPasso.Alvo(f.AlvoTipo)}.");
                return new() { Tipo = f.AlvoTipo, Min = a, Max = b };
            }
            default:
                return new() { Tipo = TipoAlvo.Livre };
        }

        static int? LerInteiro(string? s) =>
            int.TryParse(s?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    // ---------- Operações do editor ----------

    /// <summary>Passo novo com valores típicos do tipo.</summary>
    public static PassoForm Novo(TipoPasso tipo) => tipo switch
    {
        TipoPasso.Aquecimento => new() { Tipo = tipo, DuracaoValor = "10:00", AlvoTipo = TipoAlvo.Zona, Zona = "Z1-Z2" },
        TipoPasso.Desaquecimento => new() { Tipo = tipo, DuracaoValor = "10:00", AlvoTipo = TipoAlvo.Zona, Zona = "Z1" },
        TipoPasso.Corrida => new() { Tipo = tipo, DuracaoValor = "30:00", AlvoTipo = TipoAlvo.Zona, Zona = "Z2" },
        TipoPasso.Tiro => new() { Tipo = tipo, DuracaoTipo = TipoDuracao.Distancia, DuracaoValor = "400 m", AlvoTipo = TipoAlvo.Zona, Zona = "Z5" },
        TipoPasso.Recuperacao => new() { Tipo = tipo, DuracaoValor = "1:30", AlvoTipo = TipoAlvo.Livre },
        TipoPasso.Descanso => new() { Tipo = tipo, DuracaoValor = "1:00", AlvoTipo = TipoAlvo.Livre },
        TipoPasso.Repeticao => new() { Tipo = tipo, Vezes = 5, Passos = [Novo(TipoPasso.Tiro), Novo(TipoPasso.Recuperacao)] },
        _ => new() { Tipo = tipo, DuracaoTipo = TipoDuracao.Livre, AlvoTipo = TipoAlvo.Livre },
    };

    /// <summary>
    /// Aplica uma ação do editor. <paramref name="caminho"/> = índices separados por ponto ("2" ou "2.0").
    /// Ações: "adicionar" (na raiz, ou dentro da repetição em <paramref name="caminho"/>), "remover", "subir", "descer",
    /// "atualizar" (só re-renderiza). Caminho inválido é ignorado.
    /// </summary>
    public static void Aplicar(List<PassoForm> raiz, string? acao, string? caminho, TipoPasso? tipo)
    {
        switch (acao)
        {
            case "adicionar":
            {
                var novo = Novo(tipo ?? TipoPasso.Corrida);
                if (string.IsNullOrEmpty(caminho)) { raiz.Add(novo); return; }
                if (Localizar(raiz, caminho) is { } alvo && alvo.Lista[alvo.Indice].Tipo == TipoPasso.Repeticao)
                {
                    if (novo.Tipo == TipoPasso.Repeticao && Nivel(caminho) >= EstruturaValidator.MaxNivelRepeticao) return;
                    alvo.Lista[alvo.Indice].Passos.Add(novo);
                }
                return;
            }
            case "remover":
                if (Localizar(raiz, caminho) is { } r) r.Lista.RemoveAt(r.Indice);
                return;
            case "subir":
                if (Localizar(raiz, caminho) is { Indice: > 0 } s) (s.Lista[s.Indice - 1], s.Lista[s.Indice]) = (s.Lista[s.Indice], s.Lista[s.Indice - 1]);
                return;
            case "descer":
                if (Localizar(raiz, caminho) is { } d && d.Indice < d.Lista.Count - 1) (d.Lista[d.Indice + 1], d.Lista[d.Indice]) = (d.Lista[d.Indice], d.Lista[d.Indice + 1]);
                return;
        }
    }

    /// <summary>Nível de repetição do passo em <paramref name="caminho"/> (raiz = 1).</summary>
    public static int Nivel(string caminho) => caminho.Count(c => c == '.') + 1;

    private static (List<PassoForm> Lista, int Indice)? Localizar(List<PassoForm> raiz, string? caminho)
    {
        if (string.IsNullOrEmpty(caminho)) return null;
        var lista = raiz;
        var partes = caminho.Split('.');
        for (var k = 0; k < partes.Length; k++)
        {
            if (!int.TryParse(partes[k], NumberStyles.None, CultureInfo.InvariantCulture, out var i) || i < 0 || i >= lista.Count) return null;
            if (k == partes.Length - 1) return (lista, i);
            lista = lista[i].Passos;
        }
        return null;
    }
}
