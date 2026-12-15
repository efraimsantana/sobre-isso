using System.Net;
using System.Text;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

[Collection(AppCollection.Name)]
public class StorageTests(AppFixture app)
{
    [Fact]
    public async Task Upload_UrlPreAssinada_E_Exclusao()
    {
        var storage = app.Services.GetRequiredService<IFileStorage>();
        var key = $"testes/{Guid.NewGuid():N}/foto.txt";
        var conteudo = "olá, MinIO"u8.ToArray();

        await storage.UploadAsync(key, new MemoryStream(conteudo), "text/plain");
        Assert.True(await storage.ExistsAsync(key));

        // URL pré-assinada funciona sem credenciais…
        using var http = new HttpClient();
        var url = await storage.GetPresignedUrlAsync(key, TimeSpan.FromMinutes(1));
        var get = await http.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal("olá, MinIO", Encoding.UTF8.GetString(await get.Content.ReadAsByteArrayAsync()));

        // …mas o bucket é privado: sem assinatura não lê.
        var semAssinatura = await http.GetAsync(new Uri(url).GetLeftPart(UriPartial.Path));
        Assert.Equal(HttpStatusCode.Forbidden, semAssinatura.StatusCode);

        await using (var lido = await storage.OpenReadAsync(key))
            Assert.Equal(conteudo.Length, lido.Length);

        await storage.DeletePrefixAsync(key[..key.LastIndexOf('/')]);
        Assert.False(await storage.ExistsAsync(key));
    }
}
