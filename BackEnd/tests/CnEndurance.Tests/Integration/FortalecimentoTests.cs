using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Feedback;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Tests.Integration;

/// <summary>
/// Modalidade Fortalecimento (fase F1, docs/PLANO-FORTALECIMENTO.md): catálogo, prescrição, treino próprio, registro sem
/// distância e acesso indevido. Os testes ligam a flag com Modalidades:Habilitadas = [Corrida, Fortalecimento] (AppFixture).
/// </summary>
[Collection(AppCollection.Name)]
public partial class FortalecimentoTests(AppFixture app)
{
    private static readonly DateOnly Dia = new(2027, 7, 12);

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string paginaToken, string url, IEnumerable<KeyValuePair<string, string>> campos)
    {
        var html = await (await client.GetAsync(paginaToken)).Content.ReadAsStringAsync();
        var token = TokenRegex().Match(html);
        Assert.True(token.Success, $"Sem token em {paginaToken}");
        var lista = campos.ToList();
        lista.Add(new("__RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value)));
        return await client.PostAsync(url, new FormUrlEncodedContent(lista));
    }

    /// <summary>Treino de força: aquecimento + agachamento 4 × 8-10 com 62,5 kg + circuito de 3 voltas com prancha.</summary>
    private static List<KeyValuePair<string, string>> CamposForca(string nome, DateOnly? data = null)
    {
        var campos = new List<KeyValuePair<string, string>>
        {
            new("Input.Nome", nome),
            new("Input.Tipo", "Forca"),
            new("Input.Passos[0].Tipo", "Aquecimento"),
            new("Input.Passos[0].DuracaoTipo", "Tempo"),
            new("Input.Passos[0].DuracaoValor", "10:00"),
            new("Input.Passos[0].AlvoTipo", "Livre"),
            new("Input.Passos[1].Tipo", "Exercicio"),
            new("Input.Passos[1].ExNome", "Agachamento livre"),
            new("Input.Passos[1].ExSeries", "4"),
            new("Input.Passos[1].ExMedida", "Repeticoes"),
            new("Input.Passos[1].ExVolume", "8-10"),
            new("Input.Passos[1].CargaTipo", "Kg"),
            new("Input.Passos[1].CargaMin", "62,5"),
            new("Input.Passos[1].ExDescanso", "1:30"),
            new("Input.Passos[1].ExPorLado", "false"),
            new("Input.Passos[2].Tipo", "Repeticao"),
            new("Input.Passos[2].Vezes", "3"),
            new("Input.Passos[2].Passos[0].Tipo", "Exercicio"),
            new("Input.Passos[2].Passos[0].ExNome", "Prancha"),
            new("Input.Passos[2].Passos[0].ExSeries", "1"),
            new("Input.Passos[2].Passos[0].ExMedida", "Tempo"),
            new("Input.Passos[2].Passos[0].ExVolume", "45"),
            new("Input.Passos[2].Passos[0].CargaTipo", "PesoCorporal"),
        };
        if (data is DateOnly d) campos.Add(new("Input.Data", d.ToString("yyyy-MM-dd")));
        return campos;
    }

    private static void AssertEstruturaForca(EstruturaTreino e)
    {
        var ag = e.Passos[1].Exercicio!;
        Assert.Equal("Agachamento livre", ag.Nome);
        Assert.Equal((4, 8, 10, 90), (ag.Series, ag.RepeticoesMin!.Value, ag.RepeticoesMax!.Value, ag.DescansoSeg!.Value));
        Assert.Equal((TipoCarga.Kg, 62.5m), (ag.Carga!.Tipo, ag.Carga.Min!.Value));
        Assert.Equal(3, e.Passos[2].Vezes);
        Assert.Equal(45, e.Passos[2].Passos![0].Exercicio!.TempoSeg);
    }

    [Fact]
    public async Task Catalogo_ModeloDeForca_SemDistanciaComDuracaoEstimada()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var client = await app.LoginAsync(coach.Email!);
        var nome = "Força A " + Guid.NewGuid().ToString("N")[..6];

        // Editor htmx: trocar o tipo para Força troca os passos iniciais de corrida por aquecimento + exercício.
        var iniciais = await (await client.GetAsync("/catalogo/treino")).Content.ReadAsStringAsync();
        Assert.Contains("data-cn-tipos-de=\"Fortalecimento\"", iniciais);
        var troca = await PostAsync(client, "/catalogo/treino", "/catalogo/treino?handler=Passos",
        [
            new("Input.Tipo", "Forca"), new("acao", "modalidade"),
            new("Input.Passos[0].Tipo", "Aquecimento"), new("Input.Passos[0].DuracaoTipo", "Tempo"), new("Input.Passos[0].DuracaoValor", "10:00"),
            new("Input.Passos[0].AlvoTipo", "Zona"), new("Input.Passos[0].Zona", "Z1-Z2"),
            new("Input.Passos[1].Tipo", "Corrida"), new("Input.Passos[1].DuracaoTipo", "Tempo"), new("Input.Passos[1].DuracaoValor", "30:00"),
            new("Input.Passos[1].AlvoTipo", "Zona"), new("Input.Passos[1].Zona", "Z2"),
            new("Input.Passos[2].Tipo", "Desaquecimento"), new("Input.Passos[2].DuracaoTipo", "Tempo"), new("Input.Passos[2].DuracaoValor", "10:00"),
            new("Input.Passos[2].AlvoTipo", "Zona"), new("Input.Passos[2].Zona", "Z1"),
        ]);
        Assert.Equal(HttpStatusCode.OK, troca.StatusCode);
        var editor = WebUtility.HtmlDecode(await troca.Content.ReadAsStringAsync());
        Assert.Contains("name=\"Input.Passos[1].ExNome\"", editor);
        Assert.Contains("Cada lado", editor);
        Assert.DoesNotContain("name=\"Input.Passos[1].Zona\"", editor);
        Assert.DoesNotContain("name=\"Input.Passos[2]", editor);

        var criar = await PostAsync(client, "/catalogo/treino", "/catalogo/treino", CamposForca(nome));
        Assert.Equal(HttpStatusCode.Redirect, criar.StatusCode);
        WorkoutTemplate modelo = null!;
        await app.WithDbAsync(async db => modelo = await db.WorkoutTemplates.AsNoTracking().SingleAsync(t => t.CoachId == coach.Id && t.Nome == nome));
        Assert.Equal(Modalidade.Fortalecimento, modelo.Modalidade);
        Assert.Equal(TipoTreino.Forca, modelo.Tipo);
        AssertEstruturaForca(modelo.Estrutura);
        Assert.Null(modelo.DistanciaEstimadaM);
        // 600 s + 4 × 9 × 3 s + 3 × 90 s + 3 voltas × 45 s.
        Assert.Equal(600 + 108 + 270 + 135, modelo.DuracaoEstimadaSeg);

        // Edição reabre com os campos do exercício.
        var editar = WebUtility.HtmlDecode(await (await client.GetAsync($"/catalogo/treino/{modelo.Id}")).Content.ReadAsStringAsync());
        Assert.Contains("value=\"Agachamento livre\"", editar);
        Assert.Contains("value=\"62,5\"", editar);
        Assert.Contains("value=\"8-10\"", editar);
    }

    [Fact]
    public async Task Catalogo_ForcaComZona_Invalido()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var client = await app.LoginAsync(coach.Email!);
        var campos = CamposForca("Inválido " + Guid.NewGuid().ToString("N")[..6]);
        campos.RemoveAll(c => c.Key == "Input.Passos[0].AlvoTipo");
        campos.Add(new("Input.Passos[0].AlvoTipo", "Zona"));
        campos.Add(new("Input.Passos[0].Zona", "Z2"));

        var r = await PostAsync(client, "/catalogo/treino", "/catalogo/treino", campos);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("zona, pace e FC não se aplicam a fortalecimento", WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Prescrever_ForcaParaAtleta_AvisaModalidadeForaDoVinculo_EOutroTreinadorVeSoResumo()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var outro = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id); // vínculo padrão: só Corrida
        await app.VincularAsync(outro.Id, atleta.Id);
        var client = await app.LoginAsync(coach.Email!);
        var nome = "Força " + Guid.NewGuid().ToString("N")[..6];
        var novoUrl = $"/atletas/{atleta.Id}/treinos/novo";

        var criar = await PostAsync(client, novoUrl, novoUrl, CamposForca(nome, Dia));
        Assert.Equal(HttpStatusCode.Redirect, criar.StatusCode);
        ScheduledWorkout treino = null!;
        await app.WithDbAsync(async db => treino = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.AthleteId == atleta.Id && w.Nome == nome));
        Assert.Equal(Modalidade.Fortalecimento, treino.Modalidade);
        AssertEstruturaForca(treino.Estrutura);
        var depois = WebUtility.HtmlDecode(await (await client.GetAsync(criar.Headers.Location!.OriginalString)).Content.ReadAsStringAsync());
        Assert.Contains($"Fortalecimento não está no seu vínculo com {atleta.Nome}", depois);
        Assert.Contains("4 × 8–10 · 62,5 kg · desc. 1:30", depois);
        Assert.Contains("3 voltas", depois);

        // Vínculo que inclui Fortalecimento: sem aviso.
        await app.WithDbAsync(async db =>
        {
            var rel = await db.CoachingRelationships.SingleAsync(r => r.CoachId == coach.Id && r.AthleteId == atleta.Id);
            rel.Modalidades = [Modalidade.Corrida, Modalidade.Fortalecimento];
            await db.SaveChangesAsync();
        });
        var criar2 = await PostAsync(client, novoUrl, novoUrl, CamposForca(nome + " 2", Dia.AddDays(2)));
        var depois2 = WebUtility.HtmlDecode(await (await client.GetAsync(criar2.Headers.Location!.OriginalString)).Content.ReadAsStringAsync());
        Assert.DoesNotContain("não está no seu vínculo", depois2);

        // Outro treinador do atleta: só o resumo (nem nome nem exercícios).
        var outroClient = await app.LoginAsync(outro.Email!);
        var lista = WebUtility.HtmlDecode(await (await outroClient.GetAsync($"/atletas/{atleta.Id}/treinos?de={Dia:yyyy-MM-dd}")).Content.ReadAsStringAsync());
        Assert.DoesNotContain(nome, lista);
        Assert.DoesNotContain("Agachamento", lista);
        Assert.Equal(HttpStatusCode.NotFound, (await outroClient.GetAsync($"/treinos/{treino.Id}/editar")).StatusCode);
    }

    [Fact]
    public async Task AcessoIndevido_TreinadorSemVinculo_404NoTreinoENoEditor()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var semVinculo = await app.CriarUsuarioAsync(Roles.Coach);
        var client = await app.LoginAsync(coach.Email!);
        var nome = "Força " + Guid.NewGuid().ToString("N")[..6];
        var novoUrl = $"/atletas/{atleta.Id}/treinos/novo";
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, novoUrl, novoUrl, CamposForca(nome, Dia))).StatusCode);
        var treinoId = Guid.Empty;
        await app.WithDbAsync(async db => treinoId = await db.ScheduledWorkouts.Where(w => w.AthleteId == atleta.Id && w.Nome == nome).Select(w => w.Id).SingleAsync());

        var intruso = await app.LoginAsync(semVinculo.Email!);
        Assert.Equal(HttpStatusCode.NotFound, (await intruso.GetAsync(novoUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruso.GetAsync($"/treinos/{treinoId}/editar")).StatusCode);
        var htmx = CamposForca("x", Dia);
        htmx.Add(new("acao", "adicionar"));
        htmx.Add(new("tipo", "Exercicio"));
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(intruso, "/catalogo/treino", novoUrl + "?handler=Passos", htmx)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(intruso, "/catalogo/treino", $"/treinos/{treinoId}/editar?handler=Passos", htmx)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(intruso, "/catalogo/treino", novoUrl, CamposForca("invasão", Dia))).StatusCode);
    }

    [Fact]
    public async Task TreinoProprio_AtletaCriaTreinoDeForca()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(atleta.Email!);
        var nome = "Academia " + Guid.NewGuid().ToString("N")[..6];

        var criar = await PostAsync(client, "/meus-treinos/novo", "/meus-treinos/novo", CamposForca(nome, Dia));
        Assert.Equal(HttpStatusCode.Redirect, criar.StatusCode);
        await app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(x => x.AthleteId == atleta.Id && x.Nome == nome);
            Assert.Equal(atleta.Id, w.CoachId);
            Assert.Equal(Modalidade.Fortalecimento, w.Modalidade);
            AssertEstruturaForca(w.Estrutura);
        });
    }

    [Fact]
    public async Task Registrar_TreinoDeForca_SemDistanciaNemPace_ComSrpe()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var treino = await app.CriarTreinoAsync(atleta.Id, coach.Id, await app.HojeAsync(), nome: "Força A", tipo: TipoTreino.Forca, distanciaPlanejadaM: null);
        await app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.SingleAsync(x => x.Id == treino.Id);
            w.Modalidade = Modalidade.Fortalecimento;
            w.Estrutura = new EstruturaTreino
            {
                Passos = [new() { Tipo = TipoPasso.Exercicio, Exercicio = new() { Nome = "Agachamento livre", Series = 4, RepeticoesMin = 8, RepeticoesMax = 8, Carga = new() { Tipo = TipoCarga.Kg, Min = 60, Max = 60 } } }],
            };
            await db.SaveChangesAsync();
        });
        var client = await app.LoginAsync(atleta.Email!);

        var pagina = WebUtility.HtmlDecode(await client.GetStringAsync(FeedbackRoutes.RegistrarTreino(treino.Id)));
        Assert.DoesNotContain("name=\"Input.Distancia\"", pagina);
        Assert.DoesNotContain("Pace médio", pagina);
        Assert.Contains("Agachamento livre", pagina);
        Assert.Contains("4 × 8 · 60 kg", pagina);

        var resp = await client.PostFormAsync(FeedbackRoutes.RegistrarTreino(treino.Id), new()
        {
            ["Input.Resultado"] = "Concluido",
            ["Input.Distancia"] = "10", // ignorado em fortalecimento
            ["Input.Tempo"] = "50:00",
            ["Input.Rpe"] = "7",
            ["Input.Sensacao"] = "4",
            ["Input.TeveDor"] = "false",
        });
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        await app.WithDbAsync(async db =>
        {
            var e = await db.WorkoutExecutions.AsNoTracking().SingleAsync(x => x.ScheduledWorkoutId == treino.Id);
            Assert.Null(e.DistanciaRealM);
            Assert.Null(e.PaceMedioSegKm);
            Assert.Equal(3000, e.DuracaoRealSeg);
            Assert.Equal(350, e.CargaSrpe);
        });
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();
}
