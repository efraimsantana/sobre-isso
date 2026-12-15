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

    public void PreencherDe(string nome, TipoTreino tipo, string? descricao, EstruturaTreino estrutura, UnidadeDistancia unidade)
    {
        Nome = nome;
        Tipo = tipo;
        Descricao = descricao;
        Observacoes = estrutura.Observacoes;
        Passos = PassoFormMapper.ParaForm(estrutura, unidade);
    }

    public EstruturaTreino Estrutura(UnidadeDistancia unidade, List<string> erros) =>
        PassoFormMapper.ParaDominio(Passos, Observacoes, unidade, erros);

    /// <summary>Estrutura inicial de um treino novo: aquecimento, parte principal e desaquecimento.</summary>
    public static List<PassoForm> PassosIniciais() =>
    [
        PassoFormMapper.Novo(TipoPasso.Aquecimento),
        PassoFormMapper.Novo(TipoPasso.Corrida),
        PassoFormMapper.Novo(TipoPasso.Desaquecimento),
    ];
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
        PassoFormMapper.Aplicar(form.Passos, acao, caminho, tipo);
        return Montar(form, prefixo, unidade, urlHandler, previa, mostrarErros: acao == "atualizar");
    }

    public static EditorPassosView Montar(TreinoForm form, string prefixo, UnidadeDistancia unidade, string urlHandler,
        Func<EstruturaTreino, EstruturaView>? previa, bool mostrarErros = false, IEnumerable<string>? errosExtras = null)
    {
        var erros = new List<string>();
        var estrutura = form.Estrutura(unidade, erros);
        if (erros.Count == 0) erros.AddRange(EstruturaValidator.Validar(estrutura));
        EstruturaView? view = erros.Count == 0 && previa is not null ? previa(estrutura) : null;
        var lista = (mostrarErros ? erros : []).Concat(errosExtras ?? []).Distinct().ToList();
        return new EditorPassosView(form.Passos, prefixo, unidade, urlHandler, view, lista);
    }
}
