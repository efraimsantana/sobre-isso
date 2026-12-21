using System.Net;
using System.Text.Json;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;

namespace CnEndurance.Tests.Integration;

/// <summary>Página inicial pública (Pages/Index.cshtml) e manifest do PWA (atalhos e capturas de tela).</summary>
[Collection(AppCollection.Name)]
public class InicioPublicoTests(AppFixture app)
{
    [Fact]
    public async Task Visitante_ve_a_pagina_inicial_com_prints_e_botao_instalar()
    {
        var client = app.CreateBrowser();
        var resp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = await resp.Content.ReadAsStringAsync();

        Assert.Contains("data-cn-instalar-secao", html);
        // "~/" gera a URL com fingerprint (ex.: /js/instalar.abc123.js).
        Assert.Matches(@"/js/instalar(\.\w+)?\.js", html);
        foreach (var print in new[] { "treino-zona", "registro", "avaliacao" })
            Assert.Matches($@"/img/inicio/{print}(\.\w+)?\.webp", html);
        Assert.Contains("href=\"/Account/Register\"", html);
    }

    [Fact]
    public async Task Usuario_logado_vai_direto_para_hoje()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(atleta.Email!);

        var resp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal("/hoje", resp.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Manifest_tem_atalhos_e_capturas_que_existem()
    {
        var client = app.CreateBrowser();
        using var doc = JsonDocument.Parse(await client.GetStringAsync("/manifest.webmanifest"));
        var raiz = doc.RootElement;

        var atalhos = raiz.GetProperty("shortcuts").EnumerateArray().Select(a => a.GetProperty("url").GetString()).ToList();
        Assert.Equal(["/hoje", "/registrar"], atalhos);

        var capturas = raiz.GetProperty("screenshots").EnumerateArray().ToList();
        Assert.NotEmpty(capturas);
        foreach (var c in capturas)
        {
            var src = c.GetProperty("src").GetString()!;
            var img = await client.GetAsync(src);
            Assert.True(img.IsSuccessStatusCode, $"captura {src} não encontrada");
            Assert.Equal(c.GetProperty("type").GetString(), img.Content.Headers.ContentType?.MediaType);
        }
    }
}
