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
    /// <summary>"Z2" ou "Z1-Z2" (alvos Zona e ZonaFc).</summary>
    public string? Zona { get; set; }
    /// <summary>Limites do alvo: pace ("4:30"), FC, RPE ou potência (% do FTP, inteiro). Potência só com o mínimo = valor único.</summary>
    public string? AlvoMin { get; set; }
    public string? AlvoMax { get; set; }
    /// <summary>Ciclismo: cadência opcional em rpm, "90" ou "85-95".</summary>
    public string? Cadencia { get; set; }
    public string? Observacao { get; set; }
    public List<PassoForm> Passos { get; set; } = [];

    // ----- Exercício de força (passo Exercicio na modalidade Fortalecimento). Carga sempre em kg. -----
    public string? ExNome { get; set; }
    public string? ExSeries { get; set; }
    public MedidaExercicio ExMedida { get; set; } = MedidaExercicio.Repeticoes;
    /// <summary>Repetições ("10", "8-12") ou tempo ("45", "1:00"), conforme <see cref="ExMedida"/>.</summary>
    public string? ExVolume { get; set; }
    public bool ExPorLado { get; set; }
    public TipoCarga CargaTipo { get; set; } = TipoCarga.Livre;
    public string? CargaMin { get; set; }
    public string? CargaMax { get; set; }
    /// <summary>Descanso entre séries: "90", "1:30".</summary>
    public string? ExDescanso { get; set; }
    public string? ExCadencia { get; set; }
}

public enum MedidaExercicio { Repeticoes, Tempo }

/// <summary>Rótulos e ícones de passos, durações e alvos.</summary>
public static class RotulosPasso
{
    /// <summary>Em fortalecimento, repetição se chama "Circuito" (voltas); no ciclismo, o passo Corrida se chama "Pedal".</summary>
    public static string Tipo(TipoPasso t, Modalidade modalidade) => (modalidade, t) switch
    {
        (Modalidade.Fortalecimento, TipoPasso.Repeticao) => "Circuito",
        (Modalidade.Ciclismo, TipoPasso.Corrida) => "Pedal",
        _ => Tipo(t),
    };

    /// <summary>Ícone do passo por modalidade (bicicleta no passo principal do ciclismo).</summary>
    public static string Icone(TipoPasso t, Modalidade modalidade) =>
        modalidade == Modalidade.Ciclismo && t == TipoPasso.Corrida ? "bi-bicycle" : Icone(t);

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

    /// <summary>Rótulo do alvo por modalidade ("Zona de potência", "Potência (%FTP)", "Zona de FC" no ciclismo).</summary>
    public static string Alvo(TipoAlvo a, Modalidade modalidade) => ModalidadeInfo.RotuloAlvo(a, modalidade);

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

    /// <summary>Tipos de passo do editor de fortalecimento (sem passos de corrida).</summary>
    public static readonly TipoPasso[] TiposEditorFortalecimento =
    [
        TipoPasso.Aquecimento, TipoPasso.Exercicio, TipoPasso.Repeticao, TipoPasso.Descanso, TipoPasso.Desaquecimento, TipoPasso.Outro,
    ];

    /// <summary>Em fortalecimento não há zona, pace nem FC.</summary>
    public static readonly TipoAlvo[] AlvosFortalecimento = [TipoAlvo.Rpe, TipoAlvo.Livre];

    public static TipoPasso[] TiposEditorPara(Modalidade m) => m == Modalidade.Fortalecimento ? TiposEditorFortalecimento : TiposEditor;
    public static TipoAlvo[] AlvosPara(Modalidade m) => m == Modalidade.Fortalecimento ? AlvosFortalecimento : AlvosMvp;
    public static TipoDuracao[] DuracoesPara(Modalidade m) =>
        m == Modalidade.Fortalecimento ? [TipoDuracao.Tempo, TipoDuracao.Livre] : Enum.GetValues<TipoDuracao>();

    public static string Carga(TipoCarga c) => c switch
    {
        TipoCarga.Kg => "kg",
        TipoCarga.PercentualRm => "% RM",
        TipoCarga.PesoCorporal => "Peso corporal",
        TipoCarga.Rpe => "RPE",
        TipoCarga.Rir => "RIR",
        _ => "Sem carga",
    };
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
        if (p.Exercicio is { } e)
        {
            PreencherExercicio(f, e);
            return f;
        }
        f.DuracaoTipo = p.Duracao?.Tipo ?? TipoDuracao.Livre;
        f.DuracaoValor = p.Duracao switch
        {
            { Tipo: TipoDuracao.Tempo, Valor: int s } => UnitFormatter.FormatarDuracao(s),
            { Tipo: TipoDuracao.Distancia, Valor: int m } => UnitFormatter.FormatarDistanciaPasso(m, unidade),
            _ => null,
        };
        if ((p.CadenciaMin ?? p.CadenciaMax) is int rpm)
            f.Cadencia = UnitFormatter.FormatarRepeticoes(rpm, p.CadenciaMax ?? rpm).Replace('–', '-');
        var alvo = p.Alvo ?? new AlvoPasso { Tipo = TipoAlvo.Livre };
        f.AlvoTipo = alvo.Tipo;
        switch (alvo.Tipo)
        {
            case TipoAlvo.Zona or TipoAlvo.ZonaFc:
                f.Zona = alvo.Valor;
                break;
            case TipoAlvo.Potencia:
                f.AlvoMin = (alvo.Min ?? alvo.Max)?.ToString(CultureInfo.InvariantCulture);
                f.AlvoMax = alvo.Max != alvo.Min && alvo.Min is not null ? alvo.Max?.ToString(CultureInfo.InvariantCulture) : null;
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

    private static void PreencherExercicio(PassoForm f, ExercicioPrescrito e)
    {
        f.ExNome = e.Nome;
        f.ExSeries = e.Series.ToString(CultureInfo.InvariantCulture);
        if (e.TempoSeg is int t)
        {
            f.ExMedida = MedidaExercicio.Tempo;
            f.ExVolume = UnitFormatter.FormatarMinSeg(t);
        }
        else if ((e.RepeticoesMin ?? e.RepeticoesMax) is int r)
        {
            f.ExMedida = MedidaExercicio.Repeticoes;
            f.ExVolume = UnitFormatter.FormatarRepeticoes(r, e.RepeticoesMax ?? r).Replace('–', '-');
        }
        f.ExPorLado = e.PorLado;
        f.CargaTipo = e.Carga?.Tipo ?? TipoCarga.Livre;
        f.CargaMin = e.Carga?.Min is decimal a ? UnitFormatter.FormatarNumero(a) : null;
        f.CargaMax = e.Carga?.Max is decimal b && b != e.Carga.Min ? UnitFormatter.FormatarNumero(b) : null;
        f.ExDescanso = e.DescansoSeg is int d ? UnitFormatter.FormatarMinSeg(d) : null;
        f.ExCadencia = e.Cadencia;
    }

    /// <summary>Converte o editor para o domínio. Erros de leitura vão em <paramref name="erros"/> com a posição do passo.</summary>
    /// <param name="modalidade">Em Fortalecimento, passos Exercício viram <see cref="ExercicioPrescrito"/> (sem duração/alvo).</param>
    public static EstruturaTreino ParaDominio(IEnumerable<PassoForm>? passos, string? observacoes, UnidadeDistancia unidade, List<string> erros,
        Modalidade modalidade = Modalidade.Corrida) =>
        new()
        {
            Passos = Converter(passos ?? [], "", unidade, modalidade, erros),
            Observacoes = string.IsNullOrWhiteSpace(observacoes) ? null : observacoes.Trim(),
        };

    private static List<PassoTreino> Converter(IEnumerable<PassoForm> passos, string prefixo, UnidadeDistancia unidade, Modalidade modalidade, List<string> erros)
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
                    Passos = Converter(f.Passos, $"{prefixo}{i}.", unidade, modalidade, erros),
                });
                continue;
            }
            if (modalidade == Modalidade.Fortalecimento && f.Tipo == TipoPasso.Exercicio)
            {
                lista.Add(new PassoTreino { Tipo = TipoPasso.Exercicio, Exercicio = LerExercicio(f, pos, erros), Observacao = obs });
                continue;
            }
            // Cadência só existe no ciclismo: em outra modalidade o campo não aparece no editor e é ignorado.
            var (cadMin, cadMax) = modalidade == Modalidade.Ciclismo ? LerCadencia(f.Cadencia, pos, erros) : (null, null);
            lista.Add(new PassoTreino
            {
                Tipo = f.Tipo,
                Duracao = LerDuracao(f, pos, unidade, erros),
                Alvo = LerAlvo(f, pos, unidade, modalidade, erros),
                CadenciaMin = cadMin,
                CadenciaMax = cadMax,
                Observacao = obs,
            });
        }
        return lista;
    }

    private static ExercicioPrescrito LerExercicio(PassoForm f, string pos, List<string> erros)
    {
        var e = new ExercicioPrescrito
        {
            Nome = f.ExNome?.Trim() ?? "",
            PorLado = f.ExPorLado,
            Cadencia = string.IsNullOrWhiteSpace(f.ExCadencia) ? null : f.ExCadencia.Trim(),
        };
        if (int.TryParse(f.ExSeries?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var series)) e.Series = series;
        else erros.Add($"{pos}: informe as séries (ex.: 3).");

        if (f.ExMedida == MedidaExercicio.Tempo)
        {
            if (UnitFormatter.TryParseTempoCurto(f.ExVolume, out var t) && t > 0) e.TempoSeg = t;
            else erros.Add($"{pos}: tempo do exercício inválido. Use 45 (segundos) ou 1:00.");
        }
        else if (UnitFormatter.TryParseRepeticoes(f.ExVolume, out var rmin, out var rmax))
        {
            e.RepeticoesMin = rmin;
            e.RepeticoesMax = rmax;
        }
        else erros.Add($"{pos}: repetições inválidas. Use 10 ou 8-12.");

        if (!string.IsNullOrWhiteSpace(f.ExDescanso))
        {
            if (UnitFormatter.TryParseTempoCurto(f.ExDescanso, out var d)) e.DescansoSeg = d;
            else erros.Add($"{pos}: descanso inválido. Use 90 (segundos) ou 1:30.");
        }

        switch (f.CargaTipo)
        {
            case TipoCarga.Livre:
                break;
            case TipoCarga.PesoCorporal:
                e.Carga = new() { Tipo = TipoCarga.PesoCorporal };
                break;
            default:
            {
                decimal? a = null, b = null;
                if (!string.IsNullOrWhiteSpace(f.CargaMin))
                {
                    if (UnitFormatter.TryParseValorCarga(f.CargaMin, out var x)) a = x;
                    else erros.Add($"{pos}: carga inválida. Use 60 ou 62,5.");
                }
                if (!string.IsNullOrWhiteSpace(f.CargaMax))
                {
                    if (UnitFormatter.TryParseValorCarga(f.CargaMax, out var y)) b = y;
                    else erros.Add($"{pos}: carga inválida. Use 70 ou 72,5.");
                }
                if (a is decimal p1 && b is decimal p2 && p1 > p2) (a, b) = (b, a);
                e.Carga = new() { Tipo = f.CargaTipo, Min = a, Max = b ?? a };
                break;
            }
        }
        return e;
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

    /// <summary>"90", "85-95" ou "85–95 rpm" → (min, max); vazio = sem cadência.</summary>
    private static (int? Min, int? Max) LerCadencia(string? texto, string pos, List<string> erros)
    {
        if (string.IsNullOrWhiteSpace(texto)) return (null, null);
        var t = texto.Trim().ToLowerInvariant();
        if (t.EndsWith("rpm")) t = t[..^3];
        if (UnitFormatter.TryParseRepeticoes(t, out var min, out var max)) return (min, max);
        erros.Add($"{pos}: cadência inválida. Use 90 ou 85-95 (rpm).");
        return (null, null);
    }

    private static AlvoPasso LerAlvo(PassoForm f, string pos, UnidadeDistancia unidade, Modalidade modalidade, List<string> erros)
    {
        switch (f.AlvoTipo)
        {
            case TipoAlvo.Zona or TipoAlvo.ZonaFc:
            {
                var zona = f.Zona?.Trim().ToUpperInvariant().Replace(" ", "");
                var fc = f.AlvoTipo == TipoAlvo.ZonaFc;
                if (string.IsNullOrEmpty(zona)) erros.Add($"{pos}: escolha a zona.");
                else if (!(fc ? EstruturaValidator.ZonaFcValida(zona) : EstruturaValidator.ZonaValida(zona, modalidade)))
                    erros.Add($"{pos}: a zona {zona} não vale aqui (use Z1 a Z{(fc ? ModalidadeInfo.ZonaFcMaxima : ModalidadeInfo.ZonaMaxima(modalidade))}).");
                return new() { Tipo = f.AlvoTipo, Valor = zona };
            }
            case TipoAlvo.Potencia:
            {
                int? a = LerInteiro(f.AlvoMin?.Replace("%", "")), b = LerInteiro(f.AlvoMax?.Replace("%", ""));
                if ((!string.IsNullOrWhiteSpace(f.AlvoMin) && a is null) || (!string.IsNullOrWhiteSpace(f.AlvoMax) && b is null))
                    erros.Add($"{pos}: use números inteiros na potência (% do FTP), ex.: 88 e 94.");
                // Um só campo preenchido = valor único.
                return new() { Tipo = TipoAlvo.Potencia, Min = a ?? b, Max = b ?? a };
            }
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

    /// <summary>Passo novo com valores típicos do tipo e da modalidade.</summary>
    public static PassoForm Novo(TipoPasso tipo, Modalidade modalidade) => modalidade switch
    {
        Modalidade.Fortalecimento => NovoFortalecimento(tipo),
        Modalidade.Ciclismo => NovoCiclismo(tipo),
        _ => Novo(tipo),
    };

    /// <summary>Bike: tudo por tempo; zonas são de potência (Coggan).</summary>
    private static PassoForm NovoCiclismo(TipoPasso tipo) => tipo switch
    {
        TipoPasso.Aquecimento => new() { Tipo = tipo, DuracaoValor = "15:00", AlvoTipo = TipoAlvo.Zona, Zona = "Z1-Z2" },
        TipoPasso.Tiro => new() { Tipo = tipo, DuracaoValor = "3:00", AlvoTipo = TipoAlvo.Zona, Zona = "Z5" },
        TipoPasso.Recuperacao => new() { Tipo = tipo, DuracaoValor = "3:00", AlvoTipo = TipoAlvo.Zona, Zona = "Z1" },
        TipoPasso.Repeticao => new() { Tipo = tipo, Vezes = 5, Passos = [NovoCiclismo(TipoPasso.Tiro), NovoCiclismo(TipoPasso.Recuperacao)] },
        _ => Novo(tipo),
    };

    private static PassoForm NovoFortalecimento(TipoPasso tipo) => tipo switch
    {
        TipoPasso.Aquecimento => new() { Tipo = tipo, DuracaoValor = "10:00", AlvoTipo = TipoAlvo.Livre },
        TipoPasso.Desaquecimento => new() { Tipo = tipo, DuracaoValor = "5:00", AlvoTipo = TipoAlvo.Livre },
        TipoPasso.Descanso => new() { Tipo = tipo, DuracaoValor = "2:00", AlvoTipo = TipoAlvo.Livre },
        TipoPasso.Exercicio => new() { Tipo = tipo, ExSeries = "3", ExVolume = "10", ExDescanso = "1:00" },
        TipoPasso.Repeticao => new() { Tipo = tipo, Vezes = 3, Passos = [NovoExercicioCircuito(), NovoExercicioCircuito()] },
        _ => new() { Tipo = tipo, DuracaoTipo = TipoDuracao.Livre, AlvoTipo = TipoAlvo.Livre },
    };

    /// <summary>Exercício dentro de circuito: 1 série por volta, sem descanso entre séries (as voltas fazem a série).</summary>
    private static PassoForm NovoExercicioCircuito() => new() { Tipo = TipoPasso.Exercicio, ExSeries = "1", ExVolume = "10" };

    /// <summary>Passo novo com valores típicos do tipo (corrida).</summary>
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
    public static void Aplicar(List<PassoForm> raiz, string? acao, string? caminho, TipoPasso? tipo, Modalidade modalidade = Modalidade.Corrida)
    {
        switch (acao)
        {
            case "adicionar":
            {
                var padrao = modalidade == Modalidade.Fortalecimento ? TipoPasso.Exercicio : TipoPasso.Corrida;
                var novo = Novo(tipo ?? padrao, modalidade);
                if (string.IsNullOrEmpty(caminho)) { raiz.Add(novo); return; }
                if (Localizar(raiz, caminho) is { } alvo && alvo.Lista[alvo.Indice].Tipo == TipoPasso.Repeticao)
                {
                    if (novo.Tipo == TipoPasso.Repeticao && Nivel(caminho) >= EstruturaValidator.MaxNivelRepeticao) return;
                    if (modalidade == Modalidade.Fortalecimento && novo.Tipo == TipoPasso.Exercicio) novo = NovoExercicioCircuito();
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
