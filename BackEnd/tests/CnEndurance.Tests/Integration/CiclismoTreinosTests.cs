using System.Net;
using System.Text.RegularExpressions;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Plans;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>
/// Ciclismo C1 (docs/PLANO-CICLISMO.md): editor, catálogo, prescrição, plano, copiar semana, treino próprio e acesso
/// indevido. A flag Modalidades:Habilitadas inclui Ciclismo no AppFixture.
/// </summary>
[Collection(AppCollection.Name)]
public partial class CiclismoTreinosTests(AppFixture app)
{
    private static readonly DateOnly Segunda = new(2027, 8, 2);

    private static string Nome(string prefixo) => $"{prefixo} {Guid.NewGuid().ToString("N")[..6]}";

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string paginaToken, string url, IEnumerable<KeyValuePair<string, string>> campos)
    {
        var html = await (await client.GetAsync(paginaToken)).Content.ReadAsStringAsync();
        var token = TokenRegex().Match(html);
        Assert.True(token.Success, $"Sem token em {paginaToken}");
        return await client.PostAsync(url, new FormUrlEncodedContent(campos.Append(new("__RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value)))));
    }

    private static async Task<string> HtmlAsync(HttpResponseMessage r) => WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());

    /// <summary>Aquecimento Z1-Z2 (potência) + 3 × (10 min a 88–94% FTP @ 85–95 rpm + 3 min em zona de FC Z1), no rolo.</summary>
    private static List<KeyValuePair<string, string>> CamposBike(string nome, DateOnly? data = null)
    {
        var campos = new List<KeyValuePair<string, string>>
        {
            new("Input.Nome", nome),
            new("Input.Tipo", "SweetSpot"),
            new("Input.Indoor", "true"),
            new("Input.Passos[0].Tipo", "Aquecimento"),
            new("Input.Passos[0].DuracaoTipo", "Tempo"),
            new("Input.Passos[0].DuracaoValor", "15:00"),
            new("Input.Passos[0].AlvoTipo", "Zona"),
            new("Input.Passos[0].Zona", "Z1-Z2"),
            new("Input.Passos[1].Tipo", "Repeticao"),
            new("Input.Passos[1].Vezes", "3"),
            new("Input.Passos[1].Passos[0].Tipo", "Corrida"),
            new("Input.Passos[1].Passos[0].DuracaoTipo", "Tempo"),
            new("Input.Passos[1].Passos[0].DuracaoValor", "10:00"),
            new("Input.Passos[1].Passos[0].AlvoTipo", "Potencia"),
            new("Input.Passos[1].Passos[0].AlvoMin", "88"),
            new("Input.Passos[1].Passos[0].AlvoMax", "94"),
            new("Input.Passos[1].Passos[0].Cadencia", "85-95"),
            new("Input.Passos[1].Passos[1].Tipo", "Recuperacao"),
            new("Input.Passos[1].Passos[1].DuracaoTipo", "Tempo"),
            new("Input.Passos[1].Passos[1].DuracaoValor", "3:00"),
            new("Input.Passos[1].Passos[1].AlvoTipo", "ZonaFc"),
            new("Input.Passos[1].Passos[1].Zona", "Z1"),
        };
        if (data is DateOnly d) campos.Add(new("Input.Data", d.ToString("yyyy-MM-dd")));
        return campos;
    }

    private static void AssertBike(Modalidade modalidade, EstruturaTreino e)
    {
        Assert.Equal(Modalidade.Ciclismo, modalidade);
        Assert.True(e.Indoor);
        Assert.Equal((TipoAlvo.Zona, "Z1-Z2"), (e.Passos[0].Alvo!.Tipo, e.Passos[0].Alvo!.Valor));
        var bloco = e.Passos[1].Passos![0];
        Assert.Equal((TipoAlvo.Potencia, 88, 94), (bloco.Alvo!.Tipo, bloco.Alvo.Min!.Value, bloco.Alvo.Max!.Value));
        Assert.Equal((85, 95), (bloco.CadenciaMin!.Value, bloco.CadenciaMax!.Value));
        var rec = e.Passos[1].Passos![1];
        Assert.Equal((TipoAlvo.ZonaFc, "Z1"), (rec.Alvo!.Tipo, rec.Alvo.Valor));
        Assert.Null(rec.CadenciaMin);
    }

    private async Task<(ApplicationUser Coach, ApplicationUser Atleta, HttpClient Client)> CenarioAsync()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        return (coach, atleta, await app.LoginAsync(coach.Email!));
    }

    private async Task<ScheduledWorkout> TreinoAsync(Guid athleteId, string nome)
    {
        ScheduledWorkout w = null!;
        await app.WithDbAsync(async db => w = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(x => x.AthleteId == athleteId && x.Nome == nome));
        return w;
    }

    [Fact]
    public async Task Editor_TrocarParaCiclismo_MostraAlvosCadenciaEIndoor()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var client = await app.LoginAsync(coach.Email!);
        var novo = await HtmlAsync(await client.GetAsync("/catalogo/treino"));
        Assert.Contains("data-cn-tipos-de=\"Ciclismo\"", novo);
        Assert.DoesNotContain("Input.Indoor", novo);
        Assert.DoesNotContain(".Cadencia\"", novo);

        var troca = await PostAsync(client, "/catalogo/treino", "/catalogo/treino?handler=Passos",
        [
            new("Input.Tipo", "Endurance"), new("acao", "modalidade"),
            new("Input.Passos[0].Tipo", "Aquecimento"), new("Input.Passos[0].DuracaoTipo", "Tempo"), new("Input.Passos[0].DuracaoValor", "10:00"),
            new("Input.Passos[0].AlvoTipo", "Zona"), new("Input.Passos[0].Zona", "Z1-Z2"), new("Input.Passos[0].Observacao", ""),
            new("Input.Passos[1].Tipo", "Corrida"), new("Input.Passos[1].DuracaoTipo", "Tempo"), new("Input.Passos[1].DuracaoValor", "30:00"),
            new("Input.Passos[1].AlvoTipo", "Zona"), new("Input.Passos[1].Zona", "Z2"), new("Input.Passos[1].Observacao", ""),
            new("Input.Passos[2].Tipo", "Desaquecimento"), new("Input.Passos[2].DuracaoTipo", "Tempo"), new("Input.Passos[2].DuracaoValor", "10:00"),
            new("Input.Passos[2].AlvoTipo", "Zona"), new("Input.Passos[2].Zona", "Z1"), new("Input.Passos[2].Observacao", ""),
        ]);
        Assert.Equal(HttpStatusCode.OK, troca.StatusCode);
        var editor = await HtmlAsync(troca);
        Assert.Contains("name=\"Input.Indoor\"", editor);
        Assert.Contains("Indoor/rolo", editor);
        Assert.Contains("name=\"Input.Passos[1].Cadencia\"", editor);
        Assert.Contains("value=\"15:00\"", editor); // passos iniciais do ciclismo
        Assert.Contains(">Pedal<", editor);
        foreach (var rotulo in new[] { "Zona de potência", "Potência (%FTP)", "Zona de FC", "RPE", "Livre" }) Assert.Contains($">{rotulo}<", editor);
        Assert.Contains("value=\"Z7\"", editor);
        Assert.DoesNotContain("value=\"Pace\"", editor);
        Assert.DoesNotContain("value=\"Exercicio\"", editor);
        Assert.DoesNotContain("\"tipo\":\"Exercicio\"", editor);
    }

    [Fact]
    public async Task Catalogo_PotenciaZonaFcIndoorECadencia_IdaEVolta()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var client = await app.LoginAsync(coach.Email!);
        var nome = Nome("Sweet Spot");
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "/catalogo/treino", "/catalogo/treino", CamposBike(nome))).StatusCode);

        WorkoutTemplate modelo = null!;
        await app.WithDbAsync(async db => modelo = await db.WorkoutTemplates.AsNoTracking().SingleAsync(t => t.CoachId == coach.Id && t.Nome == nome));
        AssertBike(modelo.Modalidade, modelo.Estrutura);
        Assert.Null(modelo.DistanciaEstimadaM);
        Assert.Equal(900 + 3 * 780, modelo.DuracaoEstimadaSeg);

        var editar = await HtmlAsync(await client.GetAsync($"/catalogo/treino/{modelo.Id}"));
        Assert.Contains("value=\"85-95\"", editar);
        Assert.Matches("name=\"Input.Indoor\"[^>]*checked", editar);
        Assert.Matches("name=\"Input.Passos\\[1\\].Passos\\[0\\].AlvoMin\" value=\"88\"", editar);
    }

    [Fact]
    public async Task Catalogo_SoZonaDeFc_ESemIndoor()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var client = await app.LoginAsync(coach.Email!);
        var nome = Nome("Endurance FC");
        var campos = new List<KeyValuePair<string, string>>
        {
            new("Input.Nome", nome), new("Input.Tipo", "Endurance"), new("Input.Passos[0].Tipo", "Corrida"),
            new("Input.Passos[0].DuracaoTipo", "Distancia"), new("Input.Passos[0].DuracaoValor", "54"),
            new("Input.Passos[0].AlvoTipo", "ZonaFc"), new("Input.Passos[0].Zona", "Z2"),
        };
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "/catalogo/treino", "/catalogo/treino", campos)).StatusCode);
        await app.WithDbAsync(async db =>
        {
            var t = await db.WorkoutTemplates.AsNoTracking().SingleAsync(x => x.CoachId == coach.Id && x.Nome == nome);
            Assert.Null(t.Estrutura.Indoor);
            Assert.Equal((TipoAlvo.ZonaFc, "Z2"), (t.Estrutura.Passos[0].Alvo!.Tipo, t.Estrutura.Passos[0].Alvo!.Valor));
            Assert.Equal((54_000, 7200), (t.DistanciaEstimadaM, t.DuracaoEstimadaSeg)); // 27 km/h
        });
    }

    [Theory]
    [InlineData("SweetSpot", "Pace", "4:30", "pace não se aplica ao ciclismo")]
    [InlineData("SweetSpot", "Potencia", "250", "potência fora do esperado")]
    [InlineData("Rodagem", "Potencia", "90", "só valem em treinos de ciclismo")]
    public async Task Catalogo_AlvoInvalido_NaoSalva(string tipo, string alvo, string valor, string erro)
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var client = await app.LoginAsync(coach.Email!);
        var r = await PostAsync(client, "/catalogo/treino", "/catalogo/treino",
        [
            new("Input.Nome", "Inválido"), new("Input.Tipo", tipo), new("Input.Passos[0].Tipo", "Corrida"),
            new("Input.Passos[0].DuracaoTipo", "Tempo"), new("Input.Passos[0].DuracaoValor", "10:00"),
            new("Input.Passos[0].AlvoTipo", alvo), new("Input.Passos[0].AlvoMin", valor),
        ]);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains(erro, await HtmlAsync(r));
        await app.WithDbAsync(async db => Assert.False(await db.WorkoutTemplates.AnyAsync(t => t.CoachId == coach.Id)));
    }

    [Fact]
    public async Task Prescrever_Editar_ECopiarSemana()
    {
        var (coach, atleta, client) = await CenarioAsync();
        var nome = Nome("Bike");
        var novoUrl = $"/atletas/{atleta.Id}/treinos/novo";
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, novoUrl, novoUrl, CamposBike(nome, Segunda))).StatusCode);
        var w = await TreinoAsync(atleta.Id, nome);
        AssertBike(w.Modalidade, w.Estrutura);

        // Editar: desliga o indoor e reabre.
        var editarUrl = $"/treinos/{w.Id}/editar";
        Assert.Contains("name=\"Input.Indoor\"", await HtmlAsync(await client.GetAsync(editarUrl)));
        var campos = CamposBike(nome, Segunda);
        campos.RemoveAll(c => c.Key == "Input.Indoor");
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, editarUrl, editarUrl, campos)).StatusCode);
        Assert.Null((await TreinoAsync(atleta.Id, nome)).Estrutura.Indoor);
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, editarUrl, editarUrl, CamposBike(nome, Segunda))).StatusCode);

        var copia = await app.WithScopeAsync(sp => sp.GetRequiredService<ICopyWeekService>()
            .CopiarAsync(coach.Id, new PedidoCopiaSemana(atleta.Id, Segunda, Segunda.AddDays(7), [], [])));
        Assert.True(copia.Ok, string.Join(" ", copia.Erros));
        await app.WithDbAsync(async db =>
        {
            var c = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(x => x.AthleteId == atleta.Id && x.Data == Segunda.AddDays(7));
            AssertBike(c.Modalidade, c.Estrutura);
        });
    }

    [Fact]
    public async Task Descanso_FicaNaModalidadeEscolhida_NoCatalogoENoPlano()
    {
        var (coach, _, client) = await CenarioAsync();
        var nome = Nome("Folga bike");
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "/catalogo/treino", "/catalogo/treino",
            [new("Input.Nome", nome), new("Input.Modalidade", "Ciclismo"), new("Input.Tipo", "Descanso")])).StatusCode);
        WorkoutTemplate modelo = null!;
        await app.WithDbAsync(async db => modelo = await db.WorkoutTemplates.SingleAsync(t => t.CoachId == coach.Id && t.Nome == nome));
        Assert.Equal((TipoTreino.Descanso, Modalidade.Ciclismo), (modelo.Tipo, modelo.Modalidade));

        // Ao editar, o seletor abre na modalidade do treino com Descanso marcado.
        var html = await HtmlAsync(await client.GetAsync($"/catalogo/treino/{modelo.Id}"));
        Assert.Matches(@"value=""Ciclismo""[^>]*checked", html);
        Assert.Matches(@"value=""Descanso"" id=""Input_Tipo_Ciclismo_Descanso""\s+checked", html);

        // Filtro do catálogo por modalidade.
        var lista = await HtmlAsync(await client.GetAsync("/catalogo?modalidade=Ciclismo"));
        Assert.Contains(nome, lista);
        Assert.DoesNotContain(nome, await HtmlAsync(await client.GetAsync("/catalogo?modalidade=Corrida")));

        var planoId = await app.WithScopeAsync(async sp =>
            (await sp.GetRequiredService<IPlansService>().CriarAsync(coach.Id, new PlanoForm { Nome = "Folgas", NumeroSemanas = 1 })).Valor!.Id);
        var pagina = $"/planos/{planoId}";
        await PostAsync(client, pagina, $"{pagina}?handler=AdicionarItem&semana=1&dia=1",
            [new("origem", "avulso"), new("Avulso.Nome", "Folga do pedal"), new("Avulso.Modalidade", "Ciclismo"), new("Avulso.Tipo", "Descanso")]);
        TrainingPlanItem item = null!;
        await app.WithDbAsync(async db => item = await db.TrainingPlanItems.SingleAsync(i => i.PlanId == planoId));
        Assert.Equal((TipoTreino.Descanso, Modalidade.Ciclismo), (item.Tipo, item.Modalidade));
    }

    [Fact]
    public async Task Plano_ItemDoCatalogoEAvulsoZ7_Aplicar()
    {
        var (coach, atleta, client) = await CenarioAsync();
        var nome = Nome("Modelo bike");
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "/catalogo/treino", "/catalogo/treino", CamposBike(nome))).StatusCode);
        var modeloId = Guid.Empty;
        await app.WithDbAsync(async db => modeloId = await db.WorkoutTemplates.Where(t => t.CoachId == coach.Id && t.Nome == nome).Select(t => t.Id).SingleAsync());
        var planoId = await app.WithScopeAsync(async sp =>
            (await sp.GetRequiredService<IPlansService>().CriarAsync(coach.Id, new PlanoForm { Nome = "Base bike", NumeroSemanas = 1 })).Valor!.Id);

        var pagina = $"/planos/{planoId}";
        var doModelo = await PostAsync(client, pagina, $"{pagina}?handler=AdicionarItem&semana=1&dia=1", [new("origem", "modelo"), new("templateId", modeloId.ToString())]);
        Assert.Contains(nome, await HtmlAsync(doModelo));
        List<KeyValuePair<string, string>> Avulso(string tipo) =>
            [new("origem", "avulso"), new("Avulso.Nome", "Avulso " + tipo), new("Avulso.Tipo", tipo), new("Avulso.DuracaoTipo", "Tempo"), new("Avulso.Duracao", "45:00"), new("Avulso.Zona", "Z7")];
        Assert.Contains("Avulso Sprint", await HtmlAsync(await PostAsync(client, pagina, $"{pagina}?handler=AdicionarItem&semana=1&dia=3", Avulso("Sprint"))));
        Assert.Contains("Zona inválida", await HtmlAsync(await PostAsync(client, pagina, $"{pagina}?handler=AdicionarItem&semana=1&dia=4", Avulso("Rodagem"))));

        var r = await app.WithScopeAsync(sp => sp.GetRequiredService<IPlansService>().AplicarAsync(coach.Id, planoId, [atleta.Id], [], Segunda));
        Assert.True(r.Ok, string.Join(" ", r.Erros));
        Assert.Equal(2, r.Valor!.Treinos);
        var w = await TreinoAsync(atleta.Id, nome);
        AssertBike(w.Modalidade, w.Estrutura);
        var sprint = await TreinoAsync(atleta.Id, "Avulso Sprint");
        Assert.Equal((Modalidade.Ciclismo, "Z7"), (sprint.Modalidade, sprint.Estrutura.Passos[0].Alvo!.Valor));
    }

    [Fact]
    public async Task TreinoProprio_AtletaCriaBike_ETrocaDeModalidadeAoEditar()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(atleta.Email!);
        var nome = Nome("Meu pedal");
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "/meus-treinos/novo", "/meus-treinos/novo", CamposBike(nome, Segunda))).StatusCode);
        var w = await TreinoAsync(atleta.Id, nome);
        Assert.Equal(atleta.Id, w.CoachId);
        AssertBike(w.Modalidade, w.Estrutura);

        var editarUrl = $"/meus-treinos/{w.Id}/editar";
        var corrida = new List<KeyValuePair<string, string>>
        {
            new("Input.Nome", nome), new("Input.Data", $"{Segunda:yyyy-MM-dd}"), new("Input.Tipo", "Rodagem"), new("Input.Passos[0].Tipo", "Corrida"),
            new("Input.Passos[0].DuracaoTipo", "Tempo"), new("Input.Passos[0].DuracaoValor", "40:00"), new("Input.Passos[0].AlvoTipo", "Zona"), new("Input.Passos[0].Zona", "Z2"),
        };
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, editarUrl, editarUrl, corrida)).StatusCode);
        w = await TreinoAsync(atleta.Id, nome);
        Assert.Equal((Modalidade.Corrida, TipoTreino.Rodagem), (w.Modalidade, w.Tipo));
        Assert.Null(w.Estrutura.Indoor);
    }

    [Fact]
    public async Task Previa_UsaAsZonasDeBikeDoAtleta_NaoAsDeCorrida()
    {
        var (_, atleta, client) = await CenarioAsync();
        await app.WithDbAsync(async db =>
        {
            db.AthleteZones.Add(new AthleteZones { AthleteId = atleta.Id, Modalidade = Modalidade.Corrida, PaceLimiarSegKm = 270, FcLimiar = 180 });
            db.AthleteZones.Add(new AthleteZones { AthleteId = atleta.Id, Modalidade = Modalidade.Ciclismo, FtpWatts = 250, FcLimiar = 165 });
            await db.SaveChangesAsync();
        });
        var novoUrl = $"/atletas/{atleta.Id}/treinos/novo";
        var campos = CamposBike("x", Segunda).Append(new("acao", "atualizar"));
        var editor = await HtmlAsync(await PostAsync(client, novoUrl, novoUrl + "?handler=Passos", campos));
        Assert.Contains("Prévia", editor);
        // Zonas de corrida (limiar 4:30/km) não podem aparecer num treino de bike.
        Assert.DoesNotContain("/km", editor);
        Assert.Contains("220–235 W", editor);
        Assert.Contains("85–95 rpm", editor);
    }

    [Fact]
    public async Task ListaDoAtleta_AvisoOlhaAsZonasDaModalidadeDoTreino()
    {
        var (_, atleta, client) = await CenarioAsync();
        var novoUrl = $"/atletas/{atleta.Id}/treinos/novo";
        Task<string> ListaAsync() => HtmlDaListaAsync(client, atleta.Id);
        const string avisoCorrida = "ainda não tem pace de limiar", avisoFtp = "ainda não tem FTP cadastrado";

        // Sem treinos: aviso de corrida, como sempre.
        var html = await ListaAsync();
        Assert.Contains(avisoCorrida, html);
        Assert.DoesNotContain(avisoFtp, html);

        // Só treino de bike: fala de FTP e leva às zonas de ciclismo.
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, novoUrl, novoUrl, CamposBike(Nome("Bike"), Segunda))).StatusCode);
        html = await ListaAsync();
        Assert.Contains(avisoFtp, html);
        Assert.Contains($"/atletas/{atleta.Id}/zonas?modalidade=ciclismo&editar=true", html);
        Assert.DoesNotContain(avisoCorrida, html);

        // Zonas de corrida não resolvem o FTP; as de ciclismo, sim.
        await app.WithDbAsync(async db =>
        {
            db.AthleteZones.Add(new AthleteZones { AthleteId = atleta.Id, Modalidade = Modalidade.Corrida, PaceLimiarSegKm = 270 });
            await db.SaveChangesAsync();
        });
        Assert.Contains(avisoFtp, await ListaAsync());
        await app.WithDbAsync(async db =>
        {
            db.AthleteZones.Add(new AthleteZones { AthleteId = atleta.Id, Modalidade = Modalidade.Ciclismo, FtpWatts = 250 });
            await db.SaveChangesAsync();
        });
        html = await ListaAsync();
        Assert.DoesNotContain(avisoFtp, html);
        Assert.DoesNotContain(avisoCorrida, html);
    }

    private static async Task<string> HtmlDaListaAsync(HttpClient client, Guid athleteId) =>
        await HtmlAsync(await client.GetAsync($"/atletas/{athleteId}/treinos?de={Segunda:yyyy-MM-dd}"));

    [Fact]
    public async Task TreinoAntigo_SemOsCampos_Abre()
    {
        var (coach, atleta, client) = await CenarioAsync();
        var id = Guid.NewGuid();
        await app.WithDbAsync(async db =>
        {
            db.ScheduledWorkouts.Add(new ScheduledWorkout { Id = id, AthleteId = atleta.Id, CoachId = coach.Id, Data = Segunda, Nome = "Antigo", Tipo = TipoTreino.Rodagem });
            await db.SaveChangesAsync();
            const string json = """{"passos":[{"tipo":"corrida","duracao":{"tipo":"tempo","valor":1800},"alvo":{"tipo":"zona","valor":"Z2"}}]}""";
            await db.Database.ExecuteSqlAsync($"update scheduled_workouts set estrutura = {json}::jsonb where id = {id}");
        });
        var html = await HtmlAsync(await client.GetAsync($"/treinos/{id}/editar"));
        Assert.Contains("value=\"30:00\"", html);
        Assert.DoesNotContain("Input.Indoor", html);
    }

    [Fact]
    public async Task AcessoIndevido_TreinadorSemVinculo_404NoTreinoENoEditor()
    {
        var (coach, atleta, client) = await CenarioAsync();
        var nome = Nome("Bike");
        var novoUrl = $"/atletas/{atleta.Id}/treinos/novo";
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, novoUrl, novoUrl, CamposBike(nome, Segunda))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "/catalogo/treino", "/catalogo/treino", CamposBike(nome))).StatusCode);
        var editarUrl = $"/treinos/{(await TreinoAsync(atleta.Id, nome)).Id}/editar";
        var modeloUrl = "";
        await app.WithDbAsync(async db => modeloUrl = $"/catalogo/treino/{await db.WorkoutTemplates.Where(t => t.CoachId == coach.Id).Select(t => t.Id).SingleAsync()}");

        var intruso = await app.LoginAsync((await app.CriarUsuarioAsync(Roles.Coach)).Email!);
        var htmx = CamposBike("x", Segunda).Append(new("acao", "modalidade")).ToList();
        foreach (var url in new[] { novoUrl, editarUrl, modeloUrl })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await intruso.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(intruso, "/catalogo/treino", url, CamposBike("invasão", Segunda))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(intruso, "/catalogo/treino", url + "?handler=Passos", htmx)).StatusCode);
        }
        AssertBike(Modalidade.Ciclismo, (await TreinoAsync(atleta.Id, nome)).Estrutura);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();
}
