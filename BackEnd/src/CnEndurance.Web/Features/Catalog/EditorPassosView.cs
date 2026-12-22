using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Prescription;

namespace CnEndurance.Web.Features.Catalog;

/// <summary>
/// Modelo do editor de passos (Pages/Catalog/_EditorPassos.cshtml). A página que o hospeda precisa de um handler
/// POST "Passos" que receba o formulário inteiro + (acao, caminho, tipo), aplique <see cref="PassoFormMapper.Aplicar"/>
/// e devolva o partial de novo (htmx troca o editor inteiro).
/// </summary>
/// <param name="Prefixo">Prefixo dos nomes dos campos (ex.: "Input.Passos").</param>
/// <param name="UrlHandler">URL do handler htmx (ex.: /catalogo/novo?handler=Passos).</param>
/// <param name="Previa">Visualização da estrutura atual (estimativa e zonas convertidas), se houver.</param>
public sealed record EditorPassosView(
    List<PassoForm> Passos,
    string Prefixo,
    UnidadeDistancia Unidade,
    string UrlHandler,
    EstruturaView? Previa,
    IReadOnlyList<string> Erros,
    Modalidade Modalidade = Modalidade.Corrida,
    bool Indoor = false)
{
    public bool Fortalecimento => Modalidade == Modalidade.Fortalecimento;

    public bool Ciclismo => Modalidade == Modalidade.Ciclismo;

    /// <summary>Nome do campo Indoor/rolo, irmão da lista de passos ("Input.Passos" → "Input.Indoor").</summary>
    public string CampoIndoor => Prefixo[..(Prefixo.LastIndexOf('.') + 1)] + nameof(TreinoForm.Indoor);

    /// <summary>Tipos de passo do menu. No ciclismo não há passo Exercício.</summary>
    public IReadOnlyList<TipoPasso> TiposPasso => Ciclismo
        ? RotulosPasso.TiposEditor.Where(t => t != TipoPasso.Exercicio).ToList()
        : RotulosPasso.TiposEditorPara(Modalidade);

    /// <summary>Alvos do seletor: os permitidos na modalidade (em Fortalecimento, só RPE e livre).</summary>
    public IReadOnlyList<TipoAlvo> Alvos => Fortalecimento ? RotulosPasso.AlvosFortalecimento : ModalidadeInfo.AlvosPermitidos(Modalidade);

    /// <summary>
    /// Opções do seletor de zona: "Z1", "Z1-Z2", "Z2"… até a maior zona do alvo (Z7 na zona de potência, Z5 nas demais).
    /// O valor atual entra mesmo fora da lista (ex.: Z6 ao trocar de bike para corrida), para não virar Z1 sem aviso.
    /// </summary>
    public IReadOnlyList<string> OpcoesZona(TipoAlvo alvo, string? atual = null)
    {
        var maxima = alvo == TipoAlvo.ZonaFc ? ModalidadeInfo.ZonaFcMaxima : ModalidadeInfo.ZonaMaxima(Modalidade);
        var opcoes = Enumerable.Range(1, maxima).SelectMany(z => z < maxima ? new[] { $"Z{z}", $"Z{z}-Z{z + 1}" } : [$"Z{z}"]).ToList();
        if (!string.IsNullOrWhiteSpace(atual) && !opcoes.Contains(atual, StringComparer.OrdinalIgnoreCase)) opcoes.Add(atual);
        return opcoes;
    }
}
