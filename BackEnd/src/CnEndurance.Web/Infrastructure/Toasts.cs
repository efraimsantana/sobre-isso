using System.Text.Json;
using System.Text.Json.Nodes;

namespace CnEndurance.Web.Infrastructure;

public enum ToastTipo { Sucesso, Erro }

/// <summary>
/// Toast curto de confirmação (região <c>#cn-toasts</c> do <c>_Layout</c>, mostrada pelo <c>site.js</c>).
/// <list type="bullet">
/// <item>Depois de redirect: o <c>[TempData] StatusMessage</c> de sucesso, renderizado por <c>_StatusMessage</c>,
/// vira toast (<see cref="Agendar"/>); mensagem que começa com "Erro" continua como alerta na página.</item>
/// <item>Resposta htmx: <c>Response.Toast("…")</c> manda o evento <c>cn:toast</c> no cabeçalho <c>HX-Trigger</c>.</item>
/// </list>
/// </summary>
public static class Toasts
{
    public const string Evento = "cn:toast";
    private const string ChaveItems = "cn:toast";

    /// <summary>Guarda a mensagem para o <c>_Layout</c> (que roda depois do corpo da página) renderizar o toast.</summary>
    public static void Agendar(HttpContext http, string mensagem) => http.Items[ChaveItems] = mensagem;

    public static string? Agendado(HttpContext http) => http.Items[ChaveItems] as string;

    /// <summary>Toast numa resposta htmx (cabeçalho HX-Trigger, somado a eventos que já estejam nele).</summary>
    public static void Toast(this HttpResponse response, string mensagem, ToastTipo tipo = ToastTipo.Sucesso) =>
        response.AdicionarHxTrigger(Evento, new JsonObject
        {
            ["msg"] = mensagem,
            ["tipo"] = tipo == ToastTipo.Erro ? "erro" : "sucesso",
        });

    /// <summary>
    /// Acrescenta um evento ao HX-Trigger. O valor já presente pode ser a lista simples ("a, b") ou o JSON; o
    /// resultado é sempre JSON, com acentos escapados (\u00e9): o Kestrel recusa cabeçalho fora do ASCII.
    /// </summary>
    public static void AdicionarHxTrigger(this HttpResponse response, string evento, JsonNode? detalhe = null)
    {
        var atual = response.Headers["HX-Trigger"].ToString().Trim();
        var eventos = new JsonObject();
        if (atual.StartsWith('{'))
        {
            if (JsonNode.Parse(atual) is JsonObject obj)
                foreach (var (k, v) in obj.ToList()) { obj.Remove(k); eventos[k] = v; }
        }
        else
        {
            foreach (var nome in atual.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                eventos[nome] = null;
        }
        eventos[evento] = detalhe;
        response.Headers["HX-Trigger"] = eventos.ToJsonString(JsonOpcoes);
    }

    private static readonly JsonSerializerOptions JsonOpcoes = new(); // encoder padrão: escapa tudo fora do ASCII
}
