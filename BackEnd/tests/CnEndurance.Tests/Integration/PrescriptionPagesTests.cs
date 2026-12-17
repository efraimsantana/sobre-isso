using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Tests.Integration;

/// <summary>Páginas de zonas, catálogo e prescrição: fluxo completo e acesso indevido (§9) via HTTP.</summary>
[Collection(AppCollection.Name)]
public partial class PrescriptionPagesTests(AppFixture app)
{
    private static readonly DateOnly Dia = new(2027, 5, 10);

    /// <summary>POST com token antiforgery obtido de <paramref name="paginaToken"/> (handlers htmx/POST com query).</summary>
    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string paginaToken, string url, IEnumerable<KeyValuePair<string, string>> campos)
    {
        var html = await (await client.GetAsync(paginaToken)).Content.ReadAsStringAsync();
        var token = TokenRegex().Match(html);
        Assert.True(token.Success, $"Sem token em {paginaToken}");
        var lista = campos.ToList();
        lista.Add(new("__RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value)));
        return await client.PostAsync(url, new FormUrlEncodedContent(lista));
    }

    private static void AssertAcessoNegado(HttpResponseMessage r) =>
        Assert.True(r.StatusCode == HttpStatusCode.Forbidden
                    || (r.StatusCode == HttpStatusCode.Redirect && r.Headers.Location!.OriginalString.Contains("AccessDenied")),
            $"Esperava acesso negado, veio {(int)r.StatusCode} {r.Headers.Location}");

    private async Task<(ApplicationUser Coach, ApplicationUser Atleta, HttpClient CoachClient)> CenarioAsync()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        return (coach, atleta, await app.LoginAsync(coach.Email!));
    }

    private static List<KeyValuePair<string, string>> CamposTemplate(string nome) =>
    [
        new("Input.Nome", nome),
        new("Input.Tipo", "Intervalado"),
        new("Input.Tags", "pista, vo2"),
        new("Input.Passos[0].Tipo", "Aquecimento"),
        new("Input.Passos[0].DuracaoTipo", "Tempo"),
        new("Input.Passos[0].DuracaoValor", "15:00"),
        new("Input.Passos[0].AlvoTipo", "Zona"),
        new("Input.Passos[0].Zona", "Z1-Z2"),
        new("Input.Passos[1].Tipo", "Repeticao"),
        new("Input.Passos[1].Vezes", "6"),
        new("Input.Passos[1].Passos[0].Tipo", "Tiro"),
        new("Input.Passos[1].Passos[0].DuracaoTipo", "Distancia"),
        new("Input.Passos[1].Passos[0].DuracaoValor", "800 m"),
        new("Input.Passos[1].Passos[0].AlvoTipo", "Zona"),
        new("Input.Passos[1].Passos[0].Zona", "Z4"),
        new("Input.Passos[1].Passos[1].Tipo", "Recuperacao"),
        new("Input.Passos[1].Passos[1].DuracaoTipo", "Tempo"),
        new("Input.Passos[1].Passos[1].DuracaoValor", "2:00"),
        new("Input.Passos[1].Passos[1].AlvoTipo", "Livre"),
    ];

    [Fact]
    public async Task Catalogo_CriarEditarComHtmx_SoODono()
    {
        var (coach, atleta, client) = await CenarioAsync();
        var nome = "Tiros " + Guid.NewGuid().ToString("N")[..6];

        var criar = await PostAsync(client, "/catalogo/treino", "/catalogo/treino", CamposTemplate(nome));
        Assert.Equal(HttpStatusCode.Redirect, criar.StatusCode);
        WorkoutTemplate modelo = null!;
        await app.WithDbAsync(async db => modelo = await db.WorkoutTemplates.AsNoTracking().SingleAsync(x => x.CoachId == coach.Id && x.Nome == nome));
        Assert.Equal(6, modelo.Estrutura.Passos[1].Vezes);
        Assert.Equal(800, modelo.Estrutura.Passos[1].Passos![0].Duracao!.Valor);
        Assert.Equal(["pista", "vo2"], modelo.Tags);
        Assert.NotNull(modelo.DistanciaEstimadaM);

        var lista = await (await client.GetAsync("/catalogo")).Content.ReadAsStringAsync();
        Assert.Contains(nome, lista);
        var editar = await client.GetAsync($"/catalogo/treino/{modelo.Id}");
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        var htmlEditar = await editar.Content.ReadAsStringAsync();
        Assert.Contains("Input.Passos[1].Passos[0].DuracaoValor", htmlEditar);
        Assert.Contains($"hx-post=\"/catalogo/treino/{modelo.Id}?handler=Passos\"", htmlEditar);
        Assert.Contains("hx-post=\"/catalogo/treino?handler=Passos\"", await (await client.GetAsync("/catalogo/treino")).Content.ReadAsStringAsync());
        Assert.Contains($"hx-post=\"/atletas/{atleta.Id}/treinos/novo?handler=Passos\"", await (await client.GetAsync($"/atletas/{atleta.Id}/treinos/novo")).Content.ReadAsStringAsync());

        // htmx: adicionar um passo dentro da repetição devolve só o editor.
        var campos = CamposTemplate(nome);
        campos.Add(new("acao", "adicionar"));
        campos.Add(new("caminho", "1"));
        campos.Add(new("tipo", "Descanso"));
        var htmx = await PostAsync(client, $"/catalogo/treino/{modelo.Id}", $"/catalogo/treino/{modelo.Id}?handler=Passos", campos);
        Assert.Equal(HttpStatusCode.OK, htmx.StatusCode);
        var parcial = await htmx.Content.ReadAsStringAsync();
        Assert.StartsWith("<div id=\"cn-editor-passos\"", parcial.TrimStart());
        Assert.Contains("name=\"Input.Passos[1].Passos[2].Tipo\"", parcial);
        Assert.DoesNotContain("<html", parcial);

        // Outro treinador: 404. Atleta: sem acesso ao catálogo.
        var outro = await app.CriarUsuarioAsync(Roles.Coach);
        var outroClient = await app.LoginAsync(outro.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await outroClient.GetAsync($"/catalogo/treino/{modelo.Id}")).StatusCode);
        Assert.DoesNotContain(nome, await (await outroClient.GetAsync("/catalogo")).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(outroClient, "/catalogo/treino", $"/catalogo/treino/{modelo.Id}", CamposTemplate("hack"))).StatusCode);
        var atletaClient = await app.LoginAsync(atleta.Email!);
        AssertAcessoNegado(await atletaClient.GetAsync("/catalogo"));
    }

    [Fact]
    public async Task EnviarTreino_PreviaComPacesDoAtleta_EnviarEDesfazer()
    {
        var (coach, atleta, client) = await CenarioAsync();
        await app.WithDbAsync(async db =>
        {
            db.AthleteZones.Add(new AthleteZones { AthleteId = atleta.Id, PaceLimiarSegKm = 270, FcLimiar = 170, AtualizadoPorId = atleta.Id });
            await db.SaveChangesAsync();
        });
        var nome = "Envio " + Guid.NewGuid().ToString("N")[..6];
        await PostAsync(client, "/catalogo/treino", "/catalogo/treino", CamposTemplate(nome));
        Guid modeloId = default;
        await app.WithDbAsync(async db => modeloId = await db.WorkoutTemplates.Where(x => x.CoachId == coach.Id && x.Nome == nome).Select(x => x.Id).SingleAsync());

        var get = await client.GetAsync("/enviar");
        Assert.Contains(atleta.Nome, await get.Content.ReadAsStringAsync());

        List<KeyValuePair<string, string>> Pedido() =>
        [
            new("Modelo", modeloId.ToString()),
            new("Atletas", atleta.Id.ToString()),
            new("Datas", Dia.ToString("yyyy-MM-dd")),
            new("Datas", Dia.AddDays(2).ToString("yyyy-MM-dd")),
        ];

        var previa = await PostAsync(client, "/enviar", "/enviar?handler=Previa", Pedido());
        var html = WebUtility.HtmlDecode(await previa.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, previa.StatusCode);
        Assert.Contains("4:27–4:44/km", html);           // Z4 convertida com o limiar do atleta
        Assert.Contains("160–168 bpm", html);
        Assert.Contains("2 treino(s)", html);

        var enviar = await PostAsync(client, "/enviar", "/enviar?handler=Enviar", Pedido());
        Assert.Equal(HttpStatusCode.Redirect, enviar.StatusCode);
        var loteUrl = enviar.Headers.Location!.OriginalString;
        Assert.StartsWith("/enviar/lote/", loteUrl);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(loteUrl)).StatusCode);
        await app.WithDbAsync(async db => Assert.Equal(2, await db.ScheduledWorkouts.CountAsync(w => w.AthleteId == atleta.Id && w.TemplateId == modeloId)));

        // Outro treinador não vê nem desfaz o lote.
        var outro = await app.CriarUsuarioAsync(Roles.Coach);
        var outroClient = await app.LoginAsync(outro.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await outroClient.GetAsync(loteUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(outroClient, "/enviar", loteUrl + "?handler=Desfazer", [])).StatusCode);
        // Nem envia o modelo de outro / para atleta sem vínculo.
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(outroClient, "/enviar", "/enviar?handler=Enviar", Pedido())).StatusCode);

        var desfazer = await PostAsync(client, loteUrl, loteUrl + "?handler=Desfazer", []);
        Assert.Equal(HttpStatusCode.Redirect, desfazer.StatusCode);
        await app.WithDbAsync(async db => Assert.Equal(0, await db.ScheduledWorkouts.CountAsync(w => w.AthleteId == atleta.Id && w.TemplateId == modeloId)));

        var atletaClient = await app.LoginAsync(atleta.Email!);
        AssertAcessoNegado(await atletaClient.GetAsync("/enviar"));
    }

    [Fact]
    public async Task TreinosDoAtleta_AvulsoEditar_EAcessoIndevido()
    {
        var (coachA, atleta, clientA) = await CenarioAsync();
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coachB.Id, atleta.Id);
        var clientB = await app.LoginAsync(coachB.Email!);
        var semVinculo = await app.CriarUsuarioAsync(Roles.Coach, Roles.Athlete);
        var clientSem = await app.LoginAsync(semVinculo.Email!);
        var segredo = "Segredo " + Guid.NewGuid().ToString("N")[..6];
        var novoUrl = $"/atletas/{atleta.Id}/treinos/novo";

        // Treino avulso do treinador A.
        var campos = CamposTemplate(segredo).Where(c => c.Key != "Input.Tags").ToList();
        campos.Add(new("Input.Data", Dia.ToString("yyyy-MM-dd")));
        campos.Add(new("Input.Nota", "Capricha"));
        var criar = await PostAsync(clientA, novoUrl, novoUrl, campos);
        Assert.Equal(HttpStatusCode.Redirect, criar.StatusCode);
        ScheduledWorkout treino = null!;
        await app.WithDbAsync(async db => treino = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.AthleteId == atleta.Id && w.Nome == segredo));
        Assert.Equal(coachA.Id, treino.CoachId);
        Assert.Equal("Capricha", treino.NotaDoTreinador);

        var listaUrl = $"/atletas/{atleta.Id}/treinos?de={Dia:yyyy-MM-dd}";
        var listaA = await (await clientA.GetAsync(listaUrl)).Content.ReadAsStringAsync();
        Assert.Contains(segredo, listaA);
        Assert.Contains("ainda não tem pace de limiar", WebUtility.HtmlDecode(listaA)); // aviso de atleta sem zonas

        // Treinador B (também ativo): vê o dia ocupado, mas só o resumo — nem o nome do treino.
        var listaB = await clientB.GetAsync(listaUrl);
        Assert.Equal(HttpStatusCode.OK, listaB.StatusCode);
        var htmlB = await listaB.Content.ReadAsStringAsync();
        Assert.DoesNotContain(segredo, htmlB);
        Assert.Contains("Somente leitura", htmlB);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/treinos/{treino.Id}/editar")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(clientB, listaUrl, $"/atletas/{atleta.Id}/treinos?handler=Excluir",
            [new("workoutId", treino.Id.ToString())])).StatusCode);

        // B cria treino no mesmo dia → aviso de conflito.
        var camposB = CamposTemplate("Força B").Where(c => c.Key != "Input.Tags").ToList();
        camposB.Add(new("Input.Data", Dia.ToString("yyyy-MM-dd")));
        var criarB = await PostAsync(clientB, novoUrl, novoUrl, camposB);
        Assert.Equal(HttpStatusCode.Redirect, criarB.StatusCode);
        var depois = WebUtility.HtmlDecode(await (await clientB.GetAsync(criarB.Headers.Location!.OriginalString)).Content.ReadAsStringAsync());
        Assert.Contains($"Já existe Intervalado de {coachA.Nome}", depois);

        // Sem vínculo (mesmo tendo papel de treinador e atleta): 404 em tudo.
        Assert.Equal(HttpStatusCode.NotFound, (await clientSem.GetAsync(listaUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientSem.GetAsync(novoUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientSem.GetAsync($"/treinos/{treino.Id}/editar")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientSem.GetAsync($"/atletas/{atleta.Id}/zonas")).StatusCode);

        // Atleta não cria treino (nem para si) e não acessa a edição.
        var atletaClient = await app.LoginAsync(atleta.Email!);
        AssertAcessoNegado(await atletaClient.GetAsync($"/atletas/{atleta.Id}/treinos/novo"));
        AssertAcessoNegado(await atletaClient.GetAsync($"/treinos/{treino.Id}/editar"));
        var semVinculoNovo = await PostAsync(clientSem, "/catalogo/treino", $"/atletas/{semVinculo.Id}/treinos/novo", campos);
        Assert.Equal(HttpStatusCode.NotFound, semVinculoNovo.StatusCode); // treinador "para si mesmo" não tem vínculo

        // A edita (customiza) e remarca pela tela de edição.
        var edit = await clientA.GetAsync($"/treinos/{treino.Id}/editar");
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var camposEdit = CamposTemplate(segredo + " v2").Where(c => c.Key != "Input.Tags").ToList();
        camposEdit.Add(new("Input.Data", Dia.AddDays(1).ToString("yyyy-MM-dd")));
        var salvar = await PostAsync(clientA, $"/treinos/{treino.Id}/editar", $"/treinos/{treino.Id}/editar", camposEdit);
        Assert.Equal(HttpStatusCode.Redirect, salvar.StatusCode);
        await app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(x => x.Id == treino.Id);
            Assert.Equal(segredo + " v2", w.Nome);
            Assert.Equal(Dia.AddDays(1), w.Data);
        });
    }

    [Fact]
    public async Task Zonas_AtletaETreinador_RegistraQuemAlterou()
    {
        var (coach, atleta, coachClient) = await CenarioAsync();
        var atletaClient = await app.LoginAsync(atleta.Email!);

        var minhas = await atletaClient.GetAsync("/zonas");
        Assert.Equal(HttpStatusCode.OK, minhas.StatusCode);
        Assert.Contains("Ainda sem pace de limiar", WebUtility.HtmlDecode(await minhas.Content.ReadAsStringAsync()));

        var salvar = await PostAsync(atletaClient, "/zonas?editar=true", "/zonas", [new("Form.PaceLimiar", "4:30"), new("Form.FcLimiar", "170"), new("Form.MetodoFc", "Limiar")]);
        Assert.Equal(HttpStatusCode.Redirect, salvar.StatusCode);
        await app.WithDbAsync(async db =>
        {
            var z = await db.AthleteZones.AsNoTracking().SingleAsync(x => x.AthleteId == atleta.Id);
            Assert.Equal(270, z.PaceLimiarSegKm);
            Assert.Equal(atleta.Id, z.AtualizadoPorId);
        });

        var tabela = WebUtility.HtmlDecode(await (await coachClient.GetAsync($"/atletas/{atleta.Id}/zonas")).Content.ReadAsStringAsync());
        Assert.Contains("4:27–4:44/km", tabela);
        Assert.Contains("160–168 bpm", tabela);

        var url = $"/atletas/{atleta.Id}/zonas";
        var invalido = await PostAsync(coachClient, url + "?editar=true", url, [new("Form.PaceLimiar", "4:75"), new("Form.MetodoFc", "Limiar")]);
        Assert.Equal(HttpStatusCode.OK, invalido.StatusCode);
        Assert.Contains("Pace de limiar inválido", WebUtility.HtmlDecode(await invalido.Content.ReadAsStringAsync()));

        var ok = await PostAsync(coachClient, url + "?editar=true", url, [new("Form.PaceLimiar", "4:20"), new("Form.MetodoFc", "Limiar")]);
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        await app.WithDbAsync(async db => Assert.Equal(coach.Id, (await db.AthleteZones.AsNoTracking().SingleAsync(x => x.AthleteId == atleta.Id)).AtualizadoPorId));

        // Treinador sem vínculo: 404 no GET e no POST. Atleta não usa a página do treinador.
        var estranho = await app.CriarUsuarioAsync(Roles.Coach);
        var estranhoClient = await app.LoginAsync(estranho.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await estranhoClient.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(estranhoClient, "/zonas/modelo", url, [new("Form.PaceLimiar", "3:00")])).StatusCode);
        AssertAcessoNegado(await atletaClient.GetAsync(url));

        Assert.Equal(HttpStatusCode.OK, (await coachClient.GetAsync("/zonas/modelo")).StatusCode);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();
}
