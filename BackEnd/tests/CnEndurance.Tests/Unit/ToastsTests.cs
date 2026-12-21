using System.Text.Json.Nodes;
using CnEndurance.Web.Infrastructure;
using Microsoft.AspNetCore.Http;

namespace CnEndurance.Tests.Unit;

/// <summary>Toast via HX-Trigger (htmx) e agendado para o _Layout (redirect com TempData).</summary>
public class ToastsTests
{
    private static JsonObject Trigger(HttpResponse r) => JsonNode.Parse(r.Headers["HX-Trigger"].ToString())!.AsObject();

    [Fact]
    public void Toast_GravaEventoComMensagemETipo()
    {
        var http = new DefaultHttpContext();
        http.Response.Toast("Comentário enviado.");
        var evento = Trigger(http.Response)[Toasts.Evento]!;
        Assert.Equal("Comentário enviado.", (string?)evento["msg"]);
        Assert.Equal("sucesso", (string?)evento["tipo"]);
    }

    [Fact]
    public void Toast_EscapaAcentos_CabecalhoSoAscii()
    {
        var http = new DefaultHttpContext();
        http.Response.Toast("Solicitação recusada.", ToastTipo.Erro);
        var bruto = http.Response.Headers["HX-Trigger"].ToString();
        Assert.All(bruto, c => Assert.True(c < 128, $"caractere fora do ASCII: {c}"));
        Assert.Equal("erro", (string?)Trigger(http.Response)[Toasts.Evento]!["tipo"]);
    }

    [Fact]
    public void Toast_PreservaEventosJaNoCabecalho_ListaSimples()
    {
        var http = new DefaultHttpContext();
        http.Response.Headers["HX-Trigger"] = "cn:notificacoes, outro";
        http.Response.Toast("Pronto.");
        var obj = Trigger(http.Response);
        Assert.True(obj.ContainsKey("cn:notificacoes"));
        Assert.True(obj.ContainsKey("outro"));
        Assert.Equal("Pronto.", (string?)obj[Toasts.Evento]!["msg"]);
    }

    [Fact]
    public void Toast_PreservaEventosJaNoCabecalho_Json()
    {
        var http = new DefaultHttpContext();
        http.Response.Headers["HX-Trigger"] = """{"cn:notificacoes":{"n":2}}""";
        http.Response.Toast("Pronto.");
        var obj = Trigger(http.Response);
        Assert.Equal(2, (int?)obj["cn:notificacoes"]!["n"]);
        Assert.NotNull(obj[Toasts.Evento]);
    }

    [Fact]
    public void Agendar_GuardaMensagemDaRequisicao()
    {
        var http = new DefaultHttpContext();
        Assert.Null(Toasts.Agendado(http));
        Toasts.Agendar(http, "Treino registrado! Seu treinador vai ver em breve.");
        Assert.Equal("Treino registrado! Seu treinador vai ver em breve.", Toasts.Agendado(http));
    }
}
