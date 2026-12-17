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
    Modalidade Modalidade = Modalidade.Corrida)
{
    public bool Fortalecimento => Modalidade == Modalidade.Fortalecimento;

    /// <summary>Opções do seletor de zona.</summary>
    public static readonly string[] OpcoesZona = ["Z1", "Z1-Z2", "Z2", "Z2-Z3", "Z3", "Z3-Z4", "Z4", "Z4-Z5", "Z5"];
}
