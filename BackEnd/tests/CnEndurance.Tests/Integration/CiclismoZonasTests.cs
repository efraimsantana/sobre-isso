using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CnEndurance.Tests.Integration;

/// <summary>Zonas de ciclismo (abas, isolamento da corrida, acesso) e treino de bike exibido com os watts do atleta.</summary>
[Collection(AppCollection.Name)]
public class CiclismoZonasTests(AppFixture app)
{
    private const string Bike = "?modalidade=ciclismo";

    private Task<AthleteZones?> ZonasAsync(Guid atleta, Modalidade m) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<IAthleteZonesService>().ObterAsync(atleta, m));

    private static async Task<string> HtmlAsync(HttpClient c, string url)
    {
        var r = await c.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
    }

    /// <summary>POST com o token antiforgery de outra página (para alvos que respondem 404 no GET).</summary>
    private static async Task<HttpResponseMessage> PostComTokenDeAsync(HttpClient c, string paginaToken, string url, Dictionary<string, string> campos)
    {
        var html = await (await c.GetAsync(paginaToken)).Content.ReadAsStringAsync();
        var token = System.Text.RegularExpressions.Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
        Assert.True(token.Success);
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        return await c.PostAsync(url, new FormUrlEncodedContent(campos));
    }

    private async Task<ScheduledWorkout> CriarPedalAsync(Guid atleta, Guid coach, DateOnly data)
    {
        var w = new ScheduledWorkout
        {
            AthleteId = atleta, CoachId = coach, Data = data, Nome = "Pedal secreto CZT", Modalidade = Modalidade.Ciclismo, Tipo = TipoTreino.SweetSpot,
            Estrutura = new EstruturaTreino
            {
                Indoor = true,
                Passos =
                [
                    new() { Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 600 }, Alvo = new() { Tipo = TipoAlvo.Potencia, Min = 88, Max = 94 }, CadenciaMin = 85, CadenciaMax = 95 },
                    new() { Tipo = TipoPasso.Tiro, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 30 }, Alvo = new() { Tipo = TipoAlvo.Zona, Valor = "Z7" } },
                    new() { Tipo = TipoPasso.Desaquecimento, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = 600 }, Alvo = new() { Tipo = TipoAlvo.ZonaFc, Valor = "Z2" } },
                ],
            },
        };
        await app.WithDbAsync(async db => { db.ScheduledWorkouts.Add(w); await db.SaveChangesAsync(); });
        return w;
    }

    [Fact]
    public async Task SalvarUmaModalidade_NaoAfetaAOutra()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(atleta.Email!);

        var r = await client.PostFormAsync("/zonas?editar=true", new() { ["Form.PaceLimiar"] = "4:30", ["Form.FcLimiar"] = "170", ["Form.MetodoFc"] = "Limiar" });
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        r = await client.PostFormAsync("/zonas" + Bike + "&editar=true", new() { ["Form.FtpWatts"] = "250", ["Form.FcLimiar"] = "165", ["Form.MetodoFc"] = "Limiar" });
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("modalidade=ciclismo", r.Headers.Location!.ToString());

        var corrida = (await ZonasAsync(atleta.Id, Modalidade.Corrida))!;
        var bike = (await ZonasAsync(atleta.Id, Modalidade.Ciclismo))!;
        Assert.Equal((270, 170, (int?)null), (corrida.PaceLimiarSegKm!.Value, corrida.FcLimiar!.Value, corrida.FtpWatts));
        Assert.Equal((250, 165, (int?)null), (bike.FtpWatts!.Value, bike.FcLimiar!.Value, bike.PaceLimiarSegKm));

        // E vice-versa: mudar a corrida mantém a bike.
        await client.PostFormAsync("/zonas?editar=true", new() { ["Form.PaceLimiar"] = "4:20", ["Form.MetodoFc"] = "Limiar" });
        Assert.Equal(260, (await ZonasAsync(atleta.Id, Modalidade.Corrida))!.PaceLimiarSegKm);
        Assert.Equal(250, (await ZonasAsync(atleta.Id, Modalidade.Ciclismo))!.FtpWatts);

        var tabela = await HtmlAsync(client, "/zonas" + Bike);
        Assert.Contains("228–263 W", tabela);
        Assert.Contains("91–105% FTP", tabela);
        Assert.Contains("Neuromuscular", tabela);
        Assert.Contains("Modalidade das zonas", tabela);
        Assert.DoesNotContain("% FTP", await HtmlAsync(client, "/zonas"));

        var form = await HtmlAsync(client, "/zonas" + Bike + "&editar=true");
        Assert.Contains("média × 0,95", form);
        Assert.DoesNotContain("Form.PaceLimiar", form);
    }

    [Theory]
    [InlineData("700", "O FTP deve ficar entre")]
    [InlineData("abc", "Use só números inteiros")]
    public async Task FtpInvalido_MostraErro_ENaoSalva(string ftp, string erro)
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(atleta.Email!);
        var r = await client.PostFormAsync("/zonas" + Bike + "&editar=true", new() { ["Form.FtpWatts"] = ftp, ["Form.MetodoFc"] = "Limiar" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains(erro, WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()));
        Assert.Null(await ZonasAsync(atleta.Id, Modalidade.Ciclismo));
    }

    [Fact]
    public async Task ModalidadeSemZonas_404_EFlagDesligadaNaoSalva()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(atleta.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/zonas?modalidade=fortalecimento")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/zonas?modalidade=xyz")).StatusCode);

        var r = await app.WithScopeAsync(sp =>
        {
            var soCorrida = new Modalidades(Options.Create(new ModalidadesOptions { Habilitadas = [Modalidade.Corrida] }));
            var servico = new AthleteZonesService(sp.GetRequiredService<AppDbContext>(), sp.GetRequiredService<ICoachingAccess>(), soCorrida);
            return servico.SalvarAsync(atleta.Id, atleta.Id, new ZonasInput(null, 165, null, null, MetodoFc.Limiar, null, 250), Modalidade.Ciclismo);
        });
        Assert.True(r.Permitido);
        Assert.Contains("não habilitada", Assert.Single(r.Erros));
        Assert.Null(await ZonasAsync(atleta.Id, Modalidade.Ciclismo));
    }

    /// <summary>
    /// O formulário de zonas tem <c>action</c> explícito (para manter a aba): sem <c>asp-antiforgery</c> o tag helper
    /// omite o token e o POST do navegador volta 400. O PostFormAsync não pega isso porque usa o token do logout.
    /// </summary>
    [Theory]
    [InlineData("/zonas?editar=true")]
    [InlineData("/zonas" + Bike + "&editar=true")]
    [InlineData("/atletas/{0}/zonas" + Bike + "&editar=true")]
    public async Task FormularioDeZonas_TemOProprioTokenAntiforgery(string url)
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coach.Id, atleta.Id);
        var client = await app.LoginAsync((url.StartsWith("/atletas") ? coach : atleta).Email!);

        var html = await HtmlAsync(client, string.Format(url, atleta.Id));
        var form = System.Text.RegularExpressions.Regex.Match(html, "<form method=\"post\" action=\"/[^\"]*zonas[^\"]*\".*?</form>",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.True(form.Success);
        Assert.Contains("__RequestVerificationToken", form.Value);
    }

    [Fact]
    public async Task TreinadorComVinculoEdita_SemVinculo404_NoGetENoPost()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var estranho = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coach.Id, atleta.Id);
        var url = $"/atletas/{atleta.Id}/zonas" + Bike;

        var coachClient = await app.LoginAsync(coach.Email!);
        var r = await coachClient.PostFormAsync(url + "&editar=true", new() { ["Form.FtpWatts"] = "240", ["Form.MetodoFc"] = "Limiar" });
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains($"/atletas/{atleta.Id}/zonas", r.Headers.Location!.ToString());
        Assert.Equal(coach.Id, (await ZonasAsync(atleta.Id, Modalidade.Ciclismo))!.AtualizadoPorId);

        var estranhoClient = await app.LoginAsync(estranho.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await estranhoClient.GetAsync(url)).StatusCode);
        var post = await PostComTokenDeAsync(estranhoClient, "/zonas/modelo", url, new() { ["Form.FtpWatts"] = "100", ["Form.MetodoFc"] = "Limiar" });
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        Assert.Equal(240, (await ZonasAsync(atleta.Id, Modalidade.Ciclismo))!.FtpWatts);
    }

    [Fact]
    public async Task AtletaVeWattsNoHojeENoDetalhe_OutroTreinadorSoResumo_SemVinculo404()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var outro = await app.CriarUsuarioAsync(Roles.Coach);
        var estranho = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coach.Id, atleta.Id);
        await app.VincularAsync(outro.Id, atleta.Id);
        var treino = await CriarPedalAsync(atleta.Id, coach.Id, Datas.Hoje());
        var detalhe = $"/calendario?handler=Detalhe&id={treino.Id}";
        var client = await app.LoginAsync(atleta.Email!);

        // Sem FTP: só o %, com o aviso.
        var hoje = await HtmlAsync(client, "/hoje");
        Assert.Contains("88–94% FTP · 85–95 rpm", hoje);
        Assert.Contains("Cadastre o FTP para ver os watts", hoje);

        await app.WithDbAsync(async db =>
        {
            db.AthleteZones.Add(new AthleteZones { AthleteId = atleta.Id, Modalidade = Modalidade.Ciclismo, FtpWatts = 250, FcLimiar = 165, MetodoFc = MetodoFc.Limiar });
            await db.SaveChangesAsync();
        });
        foreach (var url in new[] { "/hoje", detalhe })
        {
            var html = await HtmlAsync(client, url);
            Assert.Contains("88–94% FTP · 220–235 W · 85–95 rpm", html);
            Assert.Contains("≥ 378 W", html);
            Assert.Contains("114–137 bpm", html);
            Assert.Contains("Indoor", html);
            Assert.Contains("Pedal", html);
            Assert.DoesNotContain("Cadastre o FTP", html);
        }

        var resumo = await HtmlAsync(await app.LoginAsync(outro.Email!), detalhe);
        Assert.Contains("Sweet Spot", resumo);
        Assert.Contains("Somente leitura", resumo);
        Assert.DoesNotContain("Pedal secreto CZT", resumo);
        Assert.DoesNotContain("% FTP", resumo);
        Assert.DoesNotContain("235 W", resumo);

        Assert.Equal(HttpStatusCode.NotFound, (await (await app.LoginAsync(estranho.Email!)).GetAsync(detalhe)).StatusCode);
    }
}
