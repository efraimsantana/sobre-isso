using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Páginas "Meus treinos" (treinos cadastrados pelo próprio atleta): fluxo completo e acesso indevido via HTTP.</summary>
[Collection(AppCollection.Name)]
public partial class MeusTreinosPagesTests(AppFixture app)
{
    private static readonly DateOnly Dia = new(2027, 6, 14); // segunda-feira

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd");

    /// <summary>POST com token antiforgery obtido de <paramref name="paginaToken"/> (o token vale para o usuário, não para a página).</summary>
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

    private static List<KeyValuePair<string, string>> CamposTreino(string nome, DateOnly data) =>
    [
        new("Input.Data", Iso(data)),
        new("Input.Nome", nome),
        new("Input.Tipo", "Rodagem"),
        new("Input.Passos[0].Tipo", "Corrida"),
        new("Input.Passos[0].DuracaoTipo", "Tempo"),
        new("Input.Passos[0].DuracaoValor", "40:00"),
        new("Input.Passos[0].AlvoTipo", "Zona"),
        new("Input.Passos[0].Zona", "Z2"),
    ];

    private static List<KeyValuePair<string, string>> Campos(params (string, string)[] campos) =>
        campos.Select(c => new KeyValuePair<string, string>(c.Item1, c.Item2)).ToList();

    private Task<T> DbAsync<T>(Func<AppDbContext, Task<T>> acao) =>
        app.WithScopeAsync(sp => acao(sp.GetRequiredService<AppDbContext>()));

    private Task<ScheduledWorkout> CriarTreinoAsync(Guid athleteId, Guid coachId, DateOnly data, string nome) =>
        DbAsync(async db =>
        {
            var w = new ScheduledWorkout { AthleteId = athleteId, CoachId = coachId, Data = data, Nome = nome, Tipo = TipoTreino.Intervalado };
            db.ScheduledWorkouts.Add(w);
            await db.SaveChangesAsync();
            return w;
        });

    private Task<bool> ExisteAsync(Guid workoutId) =>
        DbAsync(db => db.ScheduledWorkouts.AnyAsync(w => w.Id == workoutId));

    [Fact]
    public async Task Atleta_CadastraEditaRemarcaDuplicaEExclui_TreinoProprio()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var doTreinador = await CriarTreinoAsync(atleta.Id, coach.Id, Dia, "Tiros do treinador");
        var client = await app.LoginAsync(atleta.Email!);

        // Formulário: sem nota do treinador, editor com htmx desta página e aviso do treino do treinador no dia.
        var novo = await client.GetAsync($"/meus-treinos/novo?data={Iso(Dia)}");
        Assert.Equal(HttpStatusCode.OK, novo.StatusCode);
        var htmlNovo = WebUtility.HtmlDecode(await novo.Content.ReadAsStringAsync());
        Assert.Contains("hx-post=\"/meus-treinos/novo?handler=Passos\"", htmlNovo);
        Assert.DoesNotContain("Input.Nota", htmlNovo);
        Assert.DoesNotContain("Input.TemplateId", htmlNovo);
        Assert.Contains($"value=\"{Iso(Dia)}\"", htmlNovo);
        Assert.Contains($"de {coach.Nome} neste dia", htmlNovo);

        // htmx: conflitos e editor de passos.
        var conflitos = await client.GetAsync($"/meus-treinos/novo?handler=Conflitos&Input.Data={Iso(Dia)}");
        Assert.Contains($"de {coach.Nome} neste dia", WebUtility.HtmlDecode(await conflitos.Content.ReadAsStringAsync()));
        var passos = CamposTreino("x", Dia);
        passos.AddRange(Campos(("acao", "adicionar"), ("tipo", "Desaquecimento")));
        var htmx = await PostAsync(client, "/meus-treinos/novo", "/meus-treinos/novo?handler=Passos", passos);
        Assert.Equal(HttpStatusCode.OK, htmx.StatusCode);
        Assert.Contains("name=\"Input.Passos[1].Tipo\"", await htmx.Content.ReadAsStringAsync());

        // Cadastrar.
        var nome = "Rodagem própria " + Guid.NewGuid().ToString("N")[..6];
        var criar = await PostAsync(client, "/meus-treinos/novo", "/meus-treinos/novo", CamposTreino(nome, Dia));
        Assert.Equal(HttpStatusCode.Redirect, criar.StatusCode);
        Assert.Equal($"/meus-treinos?de={Iso(Dia)}", criar.Headers.Location!.OriginalString);
        var proprio = await DbAsync(db => db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.AthleteId == atleta.Id && w.Nome == nome));
        Assert.Equal(atleta.Id, proprio.CoachId);
        Assert.True(proprio.CriadoPeloAtleta);
        Assert.Null(proprio.TemplateId);
        Assert.Equal(TipoTreino.Rodagem, proprio.Tipo);

        // Lista: aviso de conflito, ações só no treino próprio, treino do treinador identificado e somente leitura.
        var lista = WebUtility.HtmlDecode(await (await client.GetAsync($"/meus-treinos?de={Iso(Dia)}")).Content.ReadAsStringAsync());
        Assert.Contains("Treino cadastrado para", lista);
        Assert.Contains($"de {coach.Nome} neste dia", lista);
        Assert.Contains(nome, lista);
        Assert.Contains("Tiros do treinador", lista);
        Assert.Contains($"Enviado por {coach.Nome}", lista);
        Assert.Contains($"/meus-treinos/{proprio.Id}/editar", lista);
        Assert.DoesNotContain($"/meus-treinos/{doTreinador.Id}/editar", lista);
        Assert.DoesNotContain($"value=\"{doTreinador.Id}\"", lista);
        Assert.Contains($"value=\"{proprio.Id}\"", lista);

        // Editar (conteúdo + data numa operação).
        var editar = await client.GetAsync($"/meus-treinos/{proprio.Id}/editar");
        Assert.Equal(HttpStatusCode.OK, editar.StatusCode);
        Assert.Contains(nome, WebUtility.HtmlDecode(await editar.Content.ReadAsStringAsync()));
        var nomeNovo = nome + " editado";
        var salvar = await PostAsync(client, $"/meus-treinos/{proprio.Id}/editar", $"/meus-treinos/{proprio.Id}/editar", CamposTreino(nomeNovo, Dia.AddDays(1)));
        Assert.Equal(HttpStatusCode.Redirect, salvar.StatusCode);
        var editado = await DbAsync(db => db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.Id == proprio.Id));
        Assert.Equal(nomeNovo, editado.Nome);
        Assert.Equal(Dia.AddDays(1), editado.Data);
        Assert.Equal(atleta.Id, editado.CoachId);

        // Remarcar e duplicar pela lista.
        var remarcar = await PostAsync(client, "/meus-treinos", $"/meus-treinos?handler=Remarcar&de={Iso(Dia)}",
            Campos(("workoutId", proprio.Id.ToString()), ("data", Iso(Dia.AddDays(2)))));
        Assert.Equal(HttpStatusCode.Redirect, remarcar.StatusCode);
        Assert.Equal(Dia.AddDays(2), (await DbAsync(db => db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.Id == proprio.Id))).Data);

        var duplicar = await PostAsync(client, "/meus-treinos", $"/meus-treinos?handler=Duplicar&de={Iso(Dia)}",
            Campos(("workoutId", proprio.Id.ToString()), ("data", Iso(Dia.AddDays(9)))));
        Assert.Equal(HttpStatusCode.Redirect, duplicar.StatusCode);
        var copia = await DbAsync(db => db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.AthleteId == atleta.Id && w.Nome == nomeNovo && w.Id != proprio.Id));
        Assert.Equal(Dia.AddDays(9), copia.Data);
        Assert.Equal(atleta.Id, copia.CoachId);

        // Excluir: pela tela de edição e pela lista.
        var excluir = await PostAsync(client, "/meus-treinos", $"/meus-treinos/{proprio.Id}/editar?handler=Excluir", []);
        Assert.Equal(HttpStatusCode.Redirect, excluir.StatusCode);
        Assert.False(await ExisteAsync(proprio.Id));
        var excluirLista = await PostAsync(client, "/meus-treinos", "/meus-treinos?handler=Excluir", Campos(("workoutId", copia.Id.ToString())));
        Assert.Equal(HttpStatusCode.Redirect, excluirLista.StatusCode);
        Assert.False(await ExisteAsync(copia.Id));

        // O treino do treinador continua intacto.
        Assert.True(await ExisteAsync(doTreinador.Id));
    }

    [Fact]
    public async Task Atleta_NaoAlteraTreinoDoTreinador_NemDeOutroAtleta()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var doTreinador = await CriarTreinoAsync(atleta.Id, coach.Id, Dia, "Do treinador");
        var deOutro = await CriarTreinoAsync(outro.Id, outro.Id, Dia, "Próprio do outro");
        var client = await app.LoginAsync(atleta.Email!);

        foreach (var alvo in new[] { doTreinador.Id, deOutro.Id })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/meus-treinos/{alvo}/editar")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "/meus-treinos", $"/meus-treinos/{alvo}/editar", CamposTreino("hack", Dia))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "/meus-treinos", $"/meus-treinos/{alvo}/editar?handler=Excluir", [])).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "/meus-treinos", $"/meus-treinos/{alvo}/editar?handler=Passos", CamposTreino("hack", Dia))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/meus-treinos/{alvo}/editar?handler=Conflitos&Input.Data={Iso(Dia)}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "/meus-treinos", "/meus-treinos?handler=Excluir", Campos(("workoutId", alvo.ToString())))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "/meus-treinos", "/meus-treinos?handler=Remarcar",
                Campos(("workoutId", alvo.ToString()), ("data", Iso(Dia.AddDays(3)))))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "/meus-treinos", "/meus-treinos?handler=Duplicar",
                Campos(("workoutId", alvo.ToString()), ("data", Iso(Dia.AddDays(3)))))).StatusCode);
        }

        var depois = await DbAsync(db => db.ScheduledWorkouts.AsNoTracking()
            .Where(w => w.AthleteId == atleta.Id || w.AthleteId == outro.Id).ToListAsync());
        Assert.Equal(2, depois.Count); // nada duplicado
        Assert.All(depois, w => Assert.Equal(Dia, w.Data));
        Assert.Equal("Do treinador", depois.Single(w => w.Id == doTreinador.Id).Nome);
        Assert.Equal("Próprio do outro", depois.Single(w => w.Id == deOutro.Id).Nome);

        // A lista do atleta não mostra treinos de outro atleta.
        Assert.DoesNotContain("Próprio do outro", WebUtility.HtmlDecode(await (await client.GetAsync($"/meus-treinos?de={Iso(Dia)}")).Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Treinador_SemPapelAtleta_NaoAcessaMeusTreinos_NemEditaTreinoProprioDoAtleta()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var proprio = await CriarTreinoAsync(atleta.Id, atleta.Id, Dia, "Próprio do atleta");
        var coachClient = await app.LoginAsync(coach.Email!);

        AssertAcessoNegado(await coachClient.GetAsync("/meus-treinos"));
        AssertAcessoNegado(await coachClient.GetAsync("/meus-treinos/novo"));
        AssertAcessoNegado(await coachClient.GetAsync($"/meus-treinos/{proprio.Id}/editar"));

        // Pelas páginas do treinador o treino próprio do atleta é 404 (só aparece resumido na lista dele).
        var pagina = $"/atletas/{atleta.Id}/treinos";
        Assert.Equal(HttpStatusCode.NotFound, (await coachClient.GetAsync($"/treinos/{proprio.Id}/editar")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(coachClient, pagina, $"/treinos/{proprio.Id}/editar", CamposTreino("hack", Dia))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(coachClient, pagina, $"/treinos/{proprio.Id}/editar?handler=Excluir", [])).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(coachClient, pagina, $"{pagina}?handler=Excluir", Campos(("workoutId", proprio.Id.ToString())))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(coachClient, pagina, $"{pagina}?handler=Remarcar",
            Campos(("workoutId", proprio.Id.ToString()), ("data", Iso(Dia.AddDays(1)))))).StatusCode);
        var lista = await (await coachClient.GetAsync($"{pagina}?de={Iso(Dia)}")).Content.ReadAsStringAsync();
        Assert.DoesNotContain($"/treinos/{proprio.Id}/editar", lista);

        var depois = await DbAsync(db => db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.Id == proprio.Id));
        Assert.Equal("Próprio do atleta", depois.Nome);
        Assert.Equal(Dia, depois.Data);
    }

    [Fact]
    public async Task UsuarioComDoisPapeis_NaoEditaPeloMeusTreinosOTreinoQuePrescreveu()
    {
        var coachAtleta = await app.CriarUsuarioAsync(Roles.Coach, Roles.Athlete);
        var aluno = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coachAtleta.Id, aluno.Id);
        var prescrito = await CriarTreinoAsync(aluno.Id, coachAtleta.Id, Dia, "Prescrito ao aluno");
        var client = await app.LoginAsync(coachAtleta.Email!);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/meus-treinos")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/meus-treinos/{prescrito.Id}/editar")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "/meus-treinos", "/meus-treinos?handler=Excluir", Campos(("workoutId", prescrito.Id.ToString())))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "/meus-treinos", "/meus-treinos?handler=Duplicar",
            Campos(("workoutId", prescrito.Id.ToString()), ("data", Iso(Dia.AddDays(1)))))).StatusCode);
        Assert.True(await ExisteAsync(prescrito.Id));
        Assert.Equal(1, await DbAsync(db => db.ScheduledWorkouts.CountAsync(w => w.AthleteId == aluno.Id)));
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();
}
