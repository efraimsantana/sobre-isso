namespace CnEndurance.Web.Features.Load;

/// <summary>Rotas da feature Load (para links de outras features, ex.: painel do treinador e notificações).</summary>
public static class LoadRoutes
{
    /// <summary>"Meu progresso" (atleta).</summary>
    public const string MeuProgresso = "/progresso";
    /// <summary>Alertas em aberto do treinador.</summary>
    public const string Alertas = "/alertas";
    /// <summary>"Carga do atleta" (treinador).</summary>
    public static string CargaDoAtleta(Guid athleteId) => $"/atletas/{athleteId}/carga";
}
