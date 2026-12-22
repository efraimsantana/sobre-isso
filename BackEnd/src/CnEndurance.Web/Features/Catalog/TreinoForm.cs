using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Prescription;

namespace CnEndurance.Web.Features.Catalog;

/// <summary>Campos comuns do formulário de treino (modelo do catálogo ou treino de um atleta).</summary>
public class TreinoForm
{
    public string Nome { get; set; } = "";
    public TipoTreino Tipo { get; set; } = TipoTreino.Rodagem;
    public string? Descricao { get; set; }
    public string? Observacoes { get; set; }
    public List<PassoForm> Passos { get; set; } = [];
    /// <summary>Ciclismo: treino no rolo. Desmarcado = não informado (<see cref="EstruturaTreino.Indoor"/> nulo).</summary>
    public bool Indoor { get; set; }

    private Modalidade? _modalidadeEscolhida;

    /// <summary>
    /// Modalidade do treino. Vem do tipo (os de força só existem em Fortalecimento e os de bike, em Ciclismo); só o tipo
    /// compartilhado (Descanso) usa a modalidade escolhida no seletor do formulário (<see cref="TiposTreino.ModalidadeDe(TipoTreino, Modalidade?)"/>).
    /// </summary>
    public Modalidade Modalidade
    {
        get => TiposTreino.ModalidadeDe(Tipo, _modalidadeEscolhida);
        set => _modalidadeEscolhida = value;
    }

    public void PreencherDe(string nome, TipoTreino tipo, string? descricao, EstruturaTreino estrutura, UnidadeDistancia unidade,
        Modalidade modalidade = Modalidade.Corrida)
    {
        Nome = nome;
        Tipo = tipo;
        Modalidade = modalidade;
        Descricao = descricao;
        Observacoes = estrutura.Observacoes;
        Indoor = estrutura.Indoor == true;
        Passos = PassoFormMapper.ParaForm(estrutura, unidade);
    }

    public EstruturaTreino Estrutura(UnidadeDistancia unidade, List<string> erros)
    {
        var estrutura = PassoFormMapper.ParaDominio(Passos, Observacoes, unidade, erros, Modalidade);
        estrutura.Indoor = Indoor && Modalidade == Modalidade.Ciclismo ? true : null;
        return estrutura;
    }

    /// <summary>
    /// Estrutura inicial de um treino novo. Corrida: aquecimento, parte principal e desaquecimento.
    /// Fortalecimento: aquecimento e um exercício. Ciclismo: aquecimento, pedal livre e desaquecimento.
    /// </summary>
    public static List<PassoForm> PassosIniciais(Modalidade modalidade = Modalidade.Corrida) => modalidade switch
    {
        Modalidade.Fortalecimento =>
        [
            PassoFormMapper.Novo(TipoPasso.Aquecimento, modalidade),
            PassoFormMapper.Novo(TipoPasso.Exercicio, modalidade),
        ],
        Modalidade.Ciclismo =>
        [
            PassoFormMapper.Novo(TipoPasso.Aquecimento, modalidade),
            new() { Tipo = TipoPasso.Corrida, DuracaoTipo = TipoDuracao.Livre, AlvoTipo = TipoAlvo.Livre },
            PassoFormMapper.Novo(TipoPasso.Desaquecimento, modalidade),
        ],
        _ =>
        [
            PassoFormMapper.Novo(TipoPasso.Aquecimento),
            PassoFormMapper.Novo(TipoPasso.Corrida),
            PassoFormMapper.Novo(TipoPasso.Desaquecimento),
        ],
    };

    /// <summary>Passos ainda iguais aos iniciais de alguma modalidade (o usuário não mexeu): podem ser trocados ao mudar o tipo.</summary>
    public static bool SaoIniciais(List<PassoForm> passos)
    {
        var atual = System.Text.Json.JsonSerializer.Serialize(passos);
        return passos.Count == 0 || Enum.GetValues<Modalidade>().Any(m => System.Text.Json.JsonSerializer.Serialize(PassosIniciais(m)) == atual);
    }
}

/// <summary>Formulário do modelo do catálogo.</summary>
public class TemplateForm : TreinoForm
{
    /// <summary>"pista, vo2".</summary>
    public string? Tags { get; set; }
}

public static class EditorPassos
{
    /// <summary>
    /// Trata uma ação htmx do editor e monta o modelo do partial. <paramref name="previa"/> recebe a estrutura
    /// já convertida (sem erros) e devolve a visualização (genérica no catálogo, do atleta na prescrição).
    /// </summary>
    public static EditorPassosView Processar(TreinoForm form, string prefixo, UnidadeDistancia unidade, string urlHandler,
        string? acao, string? caminho, TipoPasso? tipo, Func<EstruturaTreino, EstruturaView>? previa)
    {
        // "modalidade": o tipo do treino mudou (ex.: Rodagem → Força). Se os passos ainda são os iniciais, troca pelos da nova modalidade.
        if (acao == "modalidade" && TreinoForm.SaoIniciais(form.Passos)) form.Passos = TreinoForm.PassosIniciais(form.Modalidade);
        PassoFormMapper.Aplicar(form.Passos, acao, caminho, tipo, form.Modalidade);
        return Montar(form, prefixo, unidade, urlHandler, previa, mostrarErros: acao == "atualizar");
    }

    public static EditorPassosView Montar(TreinoForm form, string prefixo, UnidadeDistancia unidade, string urlHandler,
        Func<EstruturaTreino, EstruturaView>? previa, bool mostrarErros = false, IEnumerable<string>? errosExtras = null)
    {
        var erros = new List<string>();
        var estrutura = form.Estrutura(unidade, erros);
        if (erros.Count == 0) erros.AddRange(EstruturaValidator.Validar(estrutura, form.Modalidade));
        EstruturaView? view = erros.Count == 0 && previa is not null ? previa(estrutura) : null;
        var lista = (mostrarErros ? erros : []).Concat(errosExtras ?? []).Distinct().ToList();
        return new EditorPassosView(form.Passos, prefixo, unidade, urlHandler, view, lista, form.Modalidade, form.Indoor);
    }
}
