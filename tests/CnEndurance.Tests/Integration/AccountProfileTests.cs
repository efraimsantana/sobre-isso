using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace CnEndurance.Tests.Integration;

/// <summary>Perfil (/perfil): dados, unidade/tema com refresh das claims, foto, dados de atleta/treinador, segundo papel.</summary>
[Collection(AppCollection.Name)]
public class AccountProfileTests(AppFixture app)
{
    [Fact]
    public async Task AtualizaDados_UnidadeETema_RefletemNoCookie()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(user.Email!);
        Assert.Contains("data-bs-theme=\"dark\"", await cli.GetStringAsync("/perfil"));

        var resp = await cli.PostComTokenAsync("/perfil", "/perfil?handler=Dados", new()
        {
            ["Dados.Nome"] = "Carla Maratonista",
            ["Dados.Telefone"] = "11 99999-0000",
            ["Dados.DataNascimento"] = "1990-05-20",
            ["Dados.Unidade"] = "Milha",
            ["Dados.Tema"] = "Claro",
        });
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        await app.WithDbAsync(async db =>
        {
            var u = await db.Users.AsNoTracking().SingleAsync(x => x.Id == user.Id);
            Assert.Equal("Carla Maratonista", u.Nome);
            Assert.Equal(UnidadeDistancia.Milha, u.UnidadeDistancia);
            Assert.Equal(Tema.Claro, u.Tema);
            Assert.Equal(new DateOnly(1990, 5, 20), u.DataNascimento);
        });

        // RefreshSignInAsync: a próxima página já usa o tema claro e o novo nome (claims).
        var html = await cli.GetStringAsync("/perfil");
        Assert.Contains("data-bs-theme=\"light\"", html);
        Assert.Contains("Carla Maratonista", html);
        Assert.Matches(new Regex("id=\"un-mi\"[^>]*checked"), html);
    }

    [Fact]
    public async Task NomeVazio_NaoSalva()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(user.Email!);
        var resp = await cli.PostComTokenAsync("/perfil", "/perfil?handler=Dados", new() { ["Dados.Nome"] = "", ["Dados.Unidade"] = "Km", ["Dados.Tema"] = "Escuro" });
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("Informe seu nome", await resp.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DadosDeAtleta_E_DeTreinador()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete, Roles.Coach);
        var cli = await app.LoginAsync(user.Email!);

        await cli.PostComTokenAsync("/perfil", "/perfil?handler=Atleta", new()
        {
            ["Atleta.Objetivo"] = "Meia maratona",
            ["Atleta.NivelExperiencia"] = "Intermediario",
            ["Atleta.Sexo"] = "Feminino",
            ["Atleta.PesoKg"] = "58,5",
            ["Atleta.ObservacoesSaude"] = "Joelho direito sensível",
        });
        await cli.PostComTokenAsync("/perfil", "/perfil?handler=Treinador", new()
        {
            ["Treinador.Bio"] = "Treinadora há 10 anos.",
            ["Treinador.Cref"] = "000000-G/SP",
            ["Treinador.Especialidades"] = "Maratona, iniciantes",
            ["Treinador.CorNoCalendario"] = "#14b8a6",
            ["Treinador.AceitandoAlunos"] = "false",
        });

        await app.WithDbAsync(async db =>
        {
            var a = await db.AthleteProfiles.AsNoTracking().SingleAsync(p => p.UserId == user.Id);
            Assert.Equal("Meia maratona", a.Objetivo);
            Assert.Equal(NivelExperiencia.Intermediario, a.NivelExperiencia);
            Assert.Equal(58.5m, a.PesoKg);
            var c = await db.CoachProfiles.AsNoTracking().SingleAsync(p => p.UserId == user.Id);
            Assert.Equal("Maratona, iniciantes", c.Especialidades);
            Assert.Equal("#14B8A6", c.CorNoCalendario);
            Assert.False(c.AceitandoAlunos);
        });
    }

    [Fact]
    public async Task SoAtleta_NaoEditaDadosDeTreinador()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(user.Email!);
        var resp = await cli.PostComTokenAsync("/perfil", "/perfil?handler=Treinador", new() { ["Treinador.Bio"] = "x", ["Treinador.CorNoCalendario"] = "#000000" });
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        await app.WithDbAsync(async db => Assert.False(await db.CoachProfiles.AnyAsync(p => p.UserId == user.Id)));
    }

    [Fact]
    public async Task AtivarSegundoPapel()
    {
        // Atleta → treinador: sem aprovação, ganha código de convite e o seletor de modo.
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(atleta.Email!);
        Assert.Equal(HttpStatusCode.Redirect, (await cli.PostComTokenAsync("/perfil", "/perfil?handler=AtivarTreinador")).StatusCode);
        await app.WithDbAsync(async db =>
        {
            var c = await db.CoachProfiles.SingleAsync(p => p.UserId == atleta.Id);
            Assert.Equal(8, c.CodigoConvite.Length);
        });
        Assert.Equal(HttpStatusCode.OK, (await cli.GetAsync("/convite")).StatusCode); // cookie já tem o papel Coach

        // Treinador → atleta: exige consentimento de dados de saúde.
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var cliC = await app.LoginAsync(coach.Email!);
        await cliC.PostComTokenAsync("/perfil", "/perfil?handler=AtivarAtleta");
        await app.WithDbAsync(async db => Assert.False(await db.AthleteProfiles.AnyAsync(p => p.UserId == coach.Id)));

        await cliC.PostComTokenAsync("/perfil", "/perfil?handler=AtivarAtleta", new() { ["consentimentoDadosSaude"] = "true" });
        await app.WithDbAsync(async db =>
        {
            Assert.True(await db.AthleteProfiles.AnyAsync(p => p.UserId == coach.Id));
            Assert.NotNull((await db.Users.SingleAsync(u => u.Id == coach.Id)).ConsentimentoDadosSaudeEm);
        });
        Assert.Equal(HttpStatusCode.OK, (await cliC.GetAsync("/treinadores")).StatusCode);
    }

    [Fact]
    public async Task FotoDePerfil_EnviaTrocaERecusaNaoImagem()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(user.Email!);

        Assert.Equal(HttpStatusCode.Redirect, (await EnviarFotoAsync(cli, Imagem(SKEncodedImageFormat.Png, 800, 600), "foto.png", "image/png")).StatusCode);
        var key1 = await KeyAsync(user.Id);
        Assert.NotNull(key1);
        Assert.StartsWith($"users/{user.Id:N}/", key1); // prefixo apagado pela exclusão de conta (Privacy)
        Assert.EndsWith(".jpg", key1);
        var gravada = await LerAsync(key1);
        using (var bmp = SKBitmap.Decode(gravada))
            Assert.Equal(FotoPerfilService.LadoMaximo, Math.Max(bmp.Width, bmp.Height)); // reduzida
        Assert.Contains("X-Amz-Signature", await cli.GetStringAsync("/perfil")); // URL pré-assinada

        // Trocar apaga a antiga.
        await EnviarFotoAsync(cli, Imagem(SKEncodedImageFormat.Jpeg, 100, 100), "foto.jpg", "image/jpeg");
        var key2 = await KeyAsync(user.Id);
        Assert.NotEqual(key1, key2);
        await app.WithScopeAsync(async sp => Assert.False(await sp.GetRequiredService<IFileStorage>().ExistsAsync(key1)));

        // SVG/HTML disfarçado de imagem e "PNG" só com cabeçalho são recusados.
        await EnviarFotoAsync(cli, "<svg onload=alert(1)>"u8.ToArray(), "x.png", "image/png");
        await EnviarFotoAsync(cli, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0], "x.png", "image/png");
        Assert.Equal(key2, await KeyAsync(user.Id));
    }

    [Fact]
    public async Task FotoDePerfil_RemoveExifEGps()
    {
        var user = await app.CriarUsuarioAsync(Roles.Athlete);
        var cli = await app.LoginAsync(user.Email!);

        var comExif = ComExif(Imagem(SKEncodedImageFormat.Jpeg, 200, 120), "GPSLatitude-23.5505");
        Assert.Contains("Exif", System.Text.Encoding.Latin1.GetString(comExif));

        Assert.Equal(HttpStatusCode.Redirect, (await EnviarFotoAsync(cli, comExif, "foto.jpg", "image/jpeg")).StatusCode);
        var gravada = System.Text.Encoding.Latin1.GetString(await LerAsync((await KeyAsync(user.Id))!));
        Assert.DoesNotContain("Exif", gravada);
        Assert.DoesNotContain("GPSLatitude", gravada);
    }

    private static byte[] Imagem(SKEncodedImageFormat formato, int w, int h)
    {
        using var bmp = new SKBitmap(w, h);
        using (var canvas = new SKCanvas(bmp)) canvas.Clear(SKColors.OrangeRed);
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(formato, 90);
        return data.ToArray();
    }

    /// <summary>Insere um segmento APP1 "Exif" (com um texto marcador) logo após o SOI do JPEG.</summary>
    private static byte[] ComExif(byte[] jpeg, string marcador)
    {
        var payload = System.Text.Encoding.ASCII.GetBytes("Exif\0\0" + marcador);
        var len = payload.Length + 2;
        byte[] app1 = [0xFF, 0xE1, (byte)(len >> 8), (byte)(len & 0xFF), .. payload];
        return [.. jpeg[..2], .. app1, .. jpeg[2..]];
    }

    private Task<byte[]> LerAsync(string key) =>
        app.WithScopeAsync(async sp =>
        {
            await using var s = await sp.GetRequiredService<IFileStorage>().OpenReadAsync(key);
            using var ms = new MemoryStream();
            await s.CopyToAsync(ms);
            return ms.ToArray();
        });

    private Task<string?> KeyAsync(Guid userId) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().Users.Where(u => u.Id == userId).Select(u => u.FotoPerfilKey).SingleAsync());

    private static async Task<HttpResponseMessage> EnviarFotoAsync(HttpClient cli, byte[] bytes, string nome, string tipo)
    {
        var html = await cli.GetStringAsync("/perfil");
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value);
        var arquivo = new ByteArrayContent(bytes);
        arquivo.Headers.ContentType = new MediaTypeHeaderValue(tipo);
        var form = new MultipartFormDataContent { { arquivo, "foto", nome }, { new StringContent(token), "__RequestVerificationToken" } };
        return await cli.PostAsync("/perfil?handler=Foto", form);
    }
}
