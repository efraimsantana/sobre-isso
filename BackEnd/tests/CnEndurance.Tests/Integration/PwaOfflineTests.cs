using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;

namespace CnEndurance.Tests.Integration;

/// <summary>
/// Experiência de PWA (docs/MELHORIAS-UI.md › item 5): faixa de offline no layout, js/css próprios e o sw.js
/// guardando esses arquivos para as páginas servidas do cache. O comportamento no navegador está no E2E
/// (PwaOfflineTests do projeto CnEndurance.E2E).
/// </summary>
[Collection(AppCollection.Name)]
public class PwaOfflineTests(AppFixture app)
{
    [Theory]
    [InlineData("/hoje")]
    [InlineData("/calendario")]
    public async Task Paginas_offline_trazem_a_faixa_e_o_script_do_pwa(string url)
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(atleta.Email!);

        var html = await client.GetStringAsync(url);

        // Região viva vazia: o pwa.js só preenche quando a conexão cai.
        Assert.Contains("<div id=\"cn-offline\" class=\"cn-offline\" role=\"status\" aria-live=\"polite\"></div>", html);
        Assert.Matches(@"/js/pwa(\.\w+)?\.js", html);
        Assert.Matches(@"/css/pwa(\.\w+)?\.css", html);
    }

    [Fact]
    public async Task Pagina_offline_tambem_tem_a_faixa()
    {
        var html = await app.CreateBrowser().GetStringAsync("/offline");
        Assert.Contains("id=\"cn-offline\"", html);
        Assert.Matches(@"/js/pwa(\.\w+)?\.js", html);
    }

    [Fact]
    public async Task Service_worker_guarda_os_arquivos_do_pwa_e_marca_o_que_vem_do_cache()
    {
        var client = app.CreateBrowser();
        var sw = await client.GetStringAsync("/sw.js");

        foreach (var arquivo in new[] { "/js/pwa.js", "/css/pwa.css" })
        {
            Assert.Contains($"'{arquivo}'", sw);
            var resp = await client.GetAsync(arquivo);
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        }
        Assert.Contains("X-CN-Do-Cache", sw);
        Assert.Contains("data-cn-do-cache", sw);

        // A sonda de volta da conexão (pwa.js) usa o health check, que é público.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }
}
