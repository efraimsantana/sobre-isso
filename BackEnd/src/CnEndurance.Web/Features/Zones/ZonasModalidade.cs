using System.Text.RegularExpressions;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure;

namespace CnEndurance.Web.Features.Zones;

/// <summary>Quais modalidades têm tela de zonas, a URL de cada aba e a cor do chip de zona.</summary>
public static partial class ZonasModalidade
{
    /// <summary>Modalidades com zonas, na ordem das abas (Fortalecimento não tem; Natação entra na fase dela).</summary>
    private static readonly Modalidade[] ComZonas = [Modalidade.Corrida, Modalidade.Ciclismo];

    public static bool TemZonas(Modalidade modalidade) => ComZonas.Contains(modalidade);

    /// <summary>Abas da tela de zonas: modalidades habilitadas que têm zonas.</summary>
    public static IReadOnlyList<Modalidade> Disponiveis(IModalidades modalidades) =>
        ComZonas.Where(modalidades.EstaHabilitada).ToList();

    /// <summary>Lê <c>?modalidade=</c>: vazio = primeira aba; desconhecida, sem zonas ou desligada = null (→ 404).</summary>
    public static Modalidade? DaUrl(string? valor, IModalidades modalidades)
    {
        var abas = Disponiveis(modalidades);
        if (string.IsNullOrWhiteSpace(valor)) return abas.Count > 0 ? abas[0] : Modalidade.Corrida;
        foreach (var m in abas)
            if (string.Equals(m.ToString(), valor, StringComparison.OrdinalIgnoreCase)) return m;
        return null;
    }

    /// <summary>"/zonas?modalidade=ciclismo"; Corrida é o padrão e fica sem parâmetro.</summary>
    public static string Url(string urlBase, Modalidade modalidade, bool editar = false)
    {
        var parametros = new List<string>();
        if (modalidade != Modalidade.Corrida) parametros.Add("modalidade=" + modalidade.ToString().ToLowerInvariant());
        if (editar) parametros.Add("editar=true");
        return parametros.Count == 0 ? urlBase : urlBase + "?" + string.Join("&", parametros);
    }

    /// <summary>
    /// Classe do chip da (primeira) zona: "Z4" ou "Z4-Z5" → "cn-zone-z4". O sistema visual tem cores de Z1 a Z5;
    /// Z6 e Z7 (ciclismo) usam a da Z5, sempre com o rótulo ao lado. Null se não houver código de zona.
    /// </summary>
    public static string? Css(string? zona) =>
        PrimeiraZonaRegex().Match(zona ?? "") is { Success: true } m ? $"cn-zone-z{Math.Min(m.Groups[1].Value[0] - '0', 7)}" : null;

    [GeneratedRegex("[Zz]([1-9])")]
    private static partial Regex PrimeiraZonaRegex();
}

/// <summary>Modelo do partial Pages/Zones/_AbasModalidade.cshtml.</summary>
public sealed record AbasModalidadeView(string UrlBase, Modalidade Atual, IReadOnlyList<Modalidade> Modalidades);
