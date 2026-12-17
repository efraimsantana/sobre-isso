using System.Net;
using System.Net.Http.Headers;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Infrastructure.Auth;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace CnEndurance.Tests.Integration;

/// <summary>Registro de execução, fotos, conversa e avaliação (Fase 4) + autorização da §5/§9.</summary>
[Collection(AppCollection.Name)]
public class FeedbackTests(AppFixture app)
{
    private sealed record Cenario(ApplicationUser Atleta, ApplicationUser CoachA, ApplicationUser CoachB, ScheduledWorkout Treino);

    /// <summary>Atleta com dois treinadores ativos; treino de hoje prescrito pelo treinador A.</summary>
    private async Task<Cenario> CenarioAsync()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coachA = await app.CriarUsuarioAsync(Roles.Coach);
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coachA.Id, atleta.Id);
        await app.VincularAsync(coachB.Id, atleta.Id);
        var treino = await app.CriarTreinoAsync(atleta.Id, coachA.Id, await app.HojeAsync());
        return new Cenario(atleta, coachA, coachB, treino);
    }

    private static Dictionary<string, string> FormRegistro(string resultado = "Concluido", string rpe = "7", bool dor = false) => new()
    {
        ["Input.Resultado"] = resultado,
        ["Input.Distancia"] = "10",
        ["Input.Tempo"] = "50:00",
        ["Input.FcMedia"] = "152",
        ["Input.Rpe"] = rpe,
        ["Input.Sensacao"] = "4",
        ["Input.TeveDor"] = dor ? "true" : "false",
        ["Input.DorLocal"] = dor ? "Panturrilha esquerda" : "",
        ["Input.DorIntensidade"] = dor ? "5" : "",
        ["Input.Comentario"] = "Treino forte, terminei bem.",
    };

    [Fact]
    public async Task Atleta_RegistraExecucao_CalculaSrpeEPace()
    {
        var c = await CenarioAsync();
        var client = await app.LoginAsync(c.Atleta.Email!);

        var lista = await client.GetStringAsync("/registrar");
        Assert.Contains(c.Treino.Nome, lista);
        Assert.Contains(FeedbackRoutes.RegistrarTreino(c.Treino.Id), lista);

        var resp = await client.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id), FormRegistro());
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Equal(FeedbackRoutes.Detalhe(c.Treino.Id), resp.Headers.Location?.OriginalString);

        await app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.Include(x => x.Execution).SingleAsync(x => x.Id == c.Treino.Id);
            Assert.Equal(WorkoutStatus.Completed, w.Status);
            var e = w.Execution!;
            Assert.Equal(10000, e.DistanciaRealM);
            Assert.Equal(3000, e.DuracaoRealSeg);
            Assert.Equal(300, e.PaceMedioSegKm);   // 5:00/km
            Assert.Equal(7 * 50, e.CargaSrpe);     // RPE × minutos
            Assert.Equal(152, e.FcMedia);
        });

        var detalhe = await client.GetStringAsync(FeedbackRoutes.Detalhe(c.Treino.Id));
        Assert.Contains("5:00/km", detalhe);
        Assert.Contains("Treino registrado!", detalhe);
    }

    [Fact]
    public async Task NaoFiz_MarcaComoNaoRealizado_SemExecucao()
    {
        var c = await CenarioAsync();
        var client = await app.LoginAsync(c.Atleta.Email!);
        await client.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id), FormRegistro());
        var resp = await client.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id), new()
        {
            ["Input.Resultado"] = "NaoFiz",
            ["Input.Comentario"] = "Gripe.",
        });
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        await app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.Include(x => x.Execution).Include(x => x.Comments).SingleAsync(x => x.Id == c.Treino.Id);
            Assert.Equal(WorkoutStatus.Skipped, w.Status);
            Assert.Null(w.Execution);
            Assert.Contains(w.Comments, x => x.Texto == "Não fiz: Gripe.");
        });
    }

    [Fact]
    public async Task RegistroInvalido_MostraErros_ENaoGrava()
    {
        var c = await CenarioAsync();
        var client = await app.LoginAsync(c.Atleta.Email!);
        var form = FormRegistro(rpe: "");
        form["Input.Tempo"] = "abc";
        var resp = await client.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id), form);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        Assert.Contains("Tempo inválido", html);
        await app.WithDbAsync(async db => Assert.False(await db.WorkoutExecutions.AnyAsync(e => e.ScheduledWorkoutId == c.Treino.Id)));
    }

    [Fact]
    public async Task SoOAtletaDono_RegistraExecucao()
    {
        var c = await CenarioAsync();
        var outroAtleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var intruso = await app.LoginAsync(outroAtleta.Email!);

        Assert.Equal(HttpStatusCode.NotFound, (await intruso.GetAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id))).StatusCode);
        Assert.DoesNotContain(c.Treino.Nome, await intruso.GetStringAsync("/registrar"));

        // POST direto (token válido de outra página) também é barrado.
        var token = await intruso.AntiforgeryTokenAsync("/registrar/" + (await app.CriarTreinoAsync(outroAtleta.Id, c.CoachA.Id, await app.HojeAsync())).Id);
        var form = FormRegistro();
        form["__RequestVerificationToken"] = token;
        var post = await intruso.PostAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id), new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        await app.WithDbAsync(async db => Assert.False(await db.WorkoutExecutions.AnyAsync(e => e.ScheduledWorkoutId == c.Treino.Id)));

        // Serviço: treinador que prescreveu também não registra execução.
        await app.WithScopeAsync(async sp =>
        {
            var r = await sp.GetRequiredService<ExecutionService>().RegisterAsync(c.CoachA.Id, c.Treino.Id,
                new ExecutionInput { DuracaoSeg = 600, Rpe = 3, Sensacao = 3 });
            Assert.True(r.NotFound);
        });
    }

    [Fact]
    public async Task TreinoFuturo_NaoPodeSerRegistrado()
    {
        var c = await CenarioAsync();
        var futuro = await app.CriarTreinoAsync(c.Atleta.Id, c.CoachA.Id, (await app.HojeAsync()).AddDays(2));
        await app.WithScopeAsync(async sp =>
        {
            var r = await sp.GetRequiredService<ExecutionService>().RegisterAsync(c.Atleta.Id, futuro.Id,
                new ExecutionInput { DuracaoSeg = 600, Rpe = 3, Sensacao = 3 });
            Assert.False(r.Ok);
            Assert.False(r.NotFound);
        });
    }

    // ---------- Fotos ----------

    private static PhotoUpload Upload(byte[] dados, string nome = "foto.jpg") => new(nome, dados.LongLength, () => new MemoryStream(dados));

    [Fact]
    public async Task Fotos_MaximoCincoPorTreino_SextaRejeitada()
    {
        var c = await CenarioAsync();
        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<PhotoService>();
            var jpeg = TestData.Jpeg(320, 240);
            var r1 = await svc.AddAsync(c.Atleta.Id, c.Treino.Id, Enumerable.Range(1, 4).Select(i => Upload(jpeg, $"f{i}.jpg")).ToList());
            Assert.Equal(4, r1.Salvas);
            Assert.Empty(r1.Erros);

            // Envia 2: a 5ª entra, a 6ª é rejeitada.
            var r2 = await svc.AddAsync(c.Atleta.Id, c.Treino.Id, [Upload(jpeg, "f5.jpg"), Upload(jpeg, "f6.jpg")]);
            Assert.Equal(1, r2.Salvas);
            Assert.Contains(r2.Erros, e => e.Contains("f6.jpg") && e.Contains("Limite de 5"));

            var r3 = await svc.AddAsync(c.Atleta.Id, c.Treino.Id, [Upload(jpeg, "f7.jpg")]);
            Assert.Equal(0, r3.Salvas);
            Assert.Single(r3.Erros);
        });
        await app.WithDbAsync(async db => Assert.Equal(5, await db.WorkoutPhotos.CountAsync(p => p.ScheduledWorkoutId == c.Treino.Id)));
    }

    [Fact]
    public async Task Fotos_ArquivoMaiorQue10MB_Rejeitado()
    {
        var c = await CenarioAsync();
        // Bytes de JPEG + enchimento: passa de 10 MB.
        var grande = TestData.Jpeg(100, 100).Concat(new byte[WorkoutPhoto.MaxBytesUpload]).ToArray();
        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<PhotoService>();
            var r = await svc.AddAsync(c.Atleta.Id, c.Treino.Id, [Upload(grande, "enorme.jpg")]);
            Assert.Equal(0, r.Salvas);
            Assert.Contains(r.Erros, e => e.Contains("10 MB"));

            // Tamanho declarado menor que o real (cliente mentindo): o servidor mede o que leu.
            var mentiroso = new PhotoUpload("mentira.jpg", 1000, () => new MemoryStream(grande));
            var r2 = await svc.AddAsync(c.Atleta.Id, c.Treino.Id, [mentiroso]);
            Assert.Equal(0, r2.Salvas);
            Assert.Contains(r2.Erros, e => e.Contains("10 MB"));
        });
        await app.WithDbAsync(async db => Assert.Equal(0, await db.WorkoutPhotos.CountAsync(p => p.ScheduledWorkoutId == c.Treino.Id)));
    }

    [Fact]
    public async Task Fotos_FormatoNaoAceitoEHeicIlegivel_MensagensAmigaveis()
    {
        var c = await CenarioAsync();
        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<PhotoService>();
            var r = await svc.AddAsync(c.Atleta.Id, c.Treino.Id,
            [
                Upload("%PDF-1.7 documento"u8.ToArray(), "doc.pdf"),
                Upload("\0\0\0\u0018ftypheic\0\0\0\0mif1heic-dados-quebrados"u8.ToArray(), "IMG_0001.HEIC"),
            ]);
            Assert.Equal(0, r.Salvas);
            Assert.Contains(r.Erros, e => e.Contains("doc.pdf") && e.Contains("formato não aceito"));
            Assert.Contains(r.Erros, e => e.Contains("IMG_0001.HEIC") && e.Contains("HEIC"));
        });
    }

    [Fact]
    public async Task Fotos_UploadPeloFormulario_GravaNoStorageSemExif_EMiniatura()
    {
        var c = await CenarioAsync();
        var client = await app.LoginAsync(c.Atleta.Email!);
        var url = FeedbackRoutes.RegistrarTreino(c.Treino.Id);
        var token = await client.AntiforgeryTokenAsync(url);

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(token), "__RequestVerificationToken");
        var arquivo = new ByteArrayContent(TestData.ComExif(TestData.Jpeg(2400, 1800)));
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(arquivo, "fotosEnviadas", "corrida.jpg");
        var resp = await client.PostAsync(url + "?handler=Fotos", form);
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        var foto = await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().WorkoutPhotos.AsNoTracking().SingleAsync(p => p.ScheduledWorkoutId == c.Treino.Id));
        Assert.Equal((1600, 1200), (foto.Largura, foto.Altura));
        Assert.StartsWith(PhotoService.Prefixo(c.Atleta.Id), foto.ChaveArquivo);

        var storage = app.Services.GetRequiredService<IFileStorage>();
        await using (var s = await storage.OpenReadAsync(foto.ChaveArquivo))
        {
            var bytes = ((MemoryStream)s).ToArray();
            Assert.False(TestData.ContemExif(bytes)); // EXIF/GPS removidos no servidor
            Assert.Equal(foto.TamanhoBytes, bytes.LongLength);
        }
        Assert.True(await storage.ExistsAsync(foto.ChaveMiniatura));

        // A página de detalhe mostra a foto com URL pré-assinada.
        var detalhe = await client.GetStringAsync(FeedbackRoutes.Detalhe(c.Treino.Id));
        Assert.Contains("X-Amz-Signature", detalhe);

        // Excluir: some do banco e do storage.
        var del = await client.PostHandlerAsync(FeedbackRoutes.Detalhe(c.Treino.Id), $"ExcluirFoto&fotoId={foto.Id}", []);
        Assert.Equal(HttpStatusCode.Redirect, del.StatusCode);
        Assert.False(await storage.ExistsAsync(foto.ChaveArquivo));
        Assert.False(await storage.ExistsAsync(foto.ChaveMiniatura));
        await app.WithDbAsync(async db => Assert.False(await db.WorkoutPhotos.AnyAsync(p => p.Id == foto.Id)));
    }

    /// <summary>IFileStorage que só conta as URLs pré-assinadas geradas.</summary>
    private sealed class SpyStorage(IFileStorage inner) : IFileStorage
    {
        public int UrlsGeradas;
        public Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct = default) => inner.UploadAsync(key, content, contentType, ct);
        public Task<Stream> OpenReadAsync(string key, CancellationToken ct = default) => inner.OpenReadAsync(key, ct);
        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) => inner.ExistsAsync(key, ct);
        public Task DeleteAsync(string key, CancellationToken ct = default) => inner.DeleteAsync(key, ct);
        public Task DeletePrefixAsync(string prefix, CancellationToken ct = default) => inner.DeletePrefixAsync(prefix, ct);
        public Task<string> GetPresignedUrlAsync(string key, TimeSpan? validade = null, CancellationToken ct = default)
        {
            Interlocked.Increment(ref UrlsGeradas);
            return inner.GetPresignedUrlAsync(key, validade, ct);
        }
    }

    [Fact]
    public async Task UrlDeFoto_NaoEhGeradaSemPermissao()
    {
        var c = await CenarioAsync();
        var semVinculo = await app.CriarUsuarioAsync(Roles.Coach);
        await app.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var access = sp.GetRequiredService<ICoachingAccess>();
            var spy = new SpyStorage(sp.GetRequiredService<IFileStorage>());
            var svc = new PhotoService(db, access, spy, NullLogger<PhotoService>.Instance);
            await svc.AddAsync(c.Atleta.Id, c.Treino.Id, [Upload(TestData.Jpeg(200, 200))]);
            var treino = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(w => w.Id == c.Treino.Id);

            Assert.Null(await svc.ListAsync(c.CoachB.Id, treino));     // outro treinador do atleta
            Assert.Null(await svc.ListAsync(semVinculo.Id, treino));   // treinador sem vínculo
            Assert.Equal(0, spy.UrlsGeradas);

            var doCoachA = await svc.ListAsync(c.CoachA.Id, treino);   // treinador que prescreveu
            Assert.Single(doCoachA!);
            Assert.Equal(2, spy.UrlsGeradas);                          // foto + miniatura

            // Treinador B também não exclui, e outro atleta não envia.
            Assert.False(await svc.DeleteAsync(c.CoachA.Id, doCoachA![0].Id));
            Assert.True((await svc.AddAsync(c.CoachA.Id, c.Treino.Id, [Upload(TestData.Jpeg(50, 50))])).NotFound);
        });
    }

    // ---------- Detalhe, conversa e avaliação ----------

    [Fact]
    public async Task TreinadorB_NaoVeExecucaoFotosNemConversa_DoTreinoDoTreinadorA()
    {
        var c = await CenarioAsync();
        var atleta = await app.LoginAsync(c.Atleta.Email!);
        await atleta.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id), FormRegistro());
        await app.WithScopeAsync(sp => sp.GetRequiredService<PhotoService>().AddAsync(c.Atleta.Id, c.Treino.Id, [Upload(TestData.Jpeg(200, 200))]));
        await atleta.PostHandlerAsync(FeedbackRoutes.Detalhe(c.Treino.Id), "Comentar", new() { ["texto"] = "Mensagem secreta do atleta" });

        var coachA = await app.LoginAsync(c.CoachA.Email!);
        var paginaA = await coachA.GetStringAsync(FeedbackRoutes.Detalhe(c.Treino.Id));
        Assert.Contains("Mensagem secreta do atleta", paginaA);
        Assert.Contains("X-Amz-Signature", paginaA);
        Assert.Contains("Treino forte, terminei bem.", paginaA);

        var coachB = await app.LoginAsync(c.CoachB.Email!);
        var paginaB = await coachB.GetAsync(FeedbackRoutes.Detalhe(c.Treino.Id));
        Assert.Equal(HttpStatusCode.NotFound, paginaB.StatusCode);
        var corpoB = await paginaB.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Mensagem secreta", corpoB);
        Assert.DoesNotContain("X-Amz-Signature", corpoB);

        // Comentar e avaliar também: 404 (token obtido numa página que B pode abrir).
        var token = await coachB.AntiforgeryTokenAsync("/alertas");
        var comentar = await coachB.PostAsync(FeedbackRoutes.Detalhe(c.Treino.Id) + "?handler=Comentar",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["texto"] = "intrometido", ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.NotFound, comentar.StatusCode);
        var avaliar = await coachB.PostAsync(FeedbackRoutes.Detalhe(c.Treino.Id) + "?handler=Avaliar",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["nota"] = "1", ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.NotFound, avaliar.StatusCode);
        await app.WithDbAsync(async db =>
        {
            Assert.False(await db.WorkoutComments.AnyAsync(x => x.ScheduledWorkoutId == c.Treino.Id && x.Texto == "intrometido"));
            Assert.False(await db.CoachReviews.AnyAsync(x => x.ScheduledWorkoutId == c.Treino.Id));
        });

        // Vínculo encerrado: treinador A perde o acesso; o atleta mantém.
        await app.WithDbAsync(async db =>
        {
            var rel = await db.CoachingRelationships.SingleAsync(r => r.CoachId == c.CoachA.Id && r.AthleteId == c.Atleta.Id);
            rel.Status = CoachingStatus.Ended;
            await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.NotFound, (await coachA.GetAsync(FeedbackRoutes.Detalhe(c.Treino.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await atleta.GetAsync(FeedbackRoutes.Detalhe(c.Treino.Id))).StatusCode);
    }

    [Fact]
    public async Task Conversa_ViaHtmx_DevolveSoOParcial()
    {
        var c = await CenarioAsync();
        var coachA = await app.LoginAsync(c.CoachA.Email!);
        var url = FeedbackRoutes.Detalhe(c.Treino.Id);
        var token = await coachA.AntiforgeryTokenAsync(url);
        var req = new HttpRequestMessage(HttpMethod.Post, url + "?handler=Comentar")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["texto"] = "Como foi o aquecimento?" }),
        };
        req.Headers.Add("HX-Request", "true");
        req.Headers.Add("RequestVerificationToken", token);
        var resp = await coachA.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = await resp.Content.ReadAsStringAsync();
        Assert.StartsWith("<div id=\"cn-fb-conversa\">", html.TrimStart());
        Assert.Contains("Como foi o aquecimento?", html);
        Assert.DoesNotContain("<html", html);
    }

    [Fact]
    public async Task Desfazer_VoltaParaPlanejado_ApagaExecucaoEAvaliacao_MantemConversa()
    {
        var c = await CenarioAsync();
        var client = await app.LoginAsync(c.Atleta.Email!);
        await client.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id), FormRegistro());
        await app.WithScopeAsync(async sp =>
        {
            Assert.True((await sp.GetRequiredService<WorkoutFeedbackService>().SaveReviewAsync(c.CoachA.Id, c.Treino.Id, 4, "Boa")).Ok);
            Assert.True((await sp.GetRequiredService<WorkoutFeedbackService>().AddCommentAsync(c.Atleta.Id, c.Treino.Id, "Oi")).Ok);
        });

        // Botão aparece na página de registro e no detalhe.
        Assert.Contains("Desfazer registro", await client.GetStringAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id)));
        Assert.Contains("handler=Desfazer", await client.GetStringAsync(FeedbackRoutes.Detalhe(c.Treino.Id)));

        var resp = await client.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id) + "?handler=Desfazer", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        await app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.Include(x => x.Execution).Include(x => x.Review).SingleAsync(x => x.Id == c.Treino.Id);
            Assert.Equal(WorkoutStatus.Planned, w.Status);
            Assert.Null(w.Execution);
            Assert.Null(w.Review);
            Assert.True(await db.WorkoutComments.AnyAsync(x => x.ScheduledWorkoutId == c.Treino.Id));
        });
        Assert.Contains("Registro desfeito", await client.GetStringAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id)));

        // "Não fiz" também pode ser desfeito.
        await client.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id), FormRegistro("NaoFiz"));
        await client.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id) + "?handler=Desfazer", new Dictionary<string, string>());
        await app.WithDbAsync(async db =>
            Assert.Equal(WorkoutStatus.Planned, (await db.ScheduledWorkouts.SingleAsync(x => x.Id == c.Treino.Id)).Status));
    }

    [Fact]
    public async Task Desfazer_SoOAtletaDono()
    {
        var c = await CenarioAsync();
        await app.ExecutarDiretoAsync(c.Treino.Id, 8000, 2400);

        var outroAtleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var intruso = await app.LoginAsync(outroAtleta.Email!);
        var token = await intruso.AntiforgeryTokenAsync("/registrar/" + (await app.CriarTreinoAsync(outroAtleta.Id, c.CoachA.Id, await app.HojeAsync())).Id);
        var post = await intruso.PostAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id) + "?handler=Desfazer",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);

        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<ExecutionService>();
            Assert.True((await svc.UndoAsync(c.CoachA.Id, c.Treino.Id)).NotFound); // nem o treinador que prescreveu
            Assert.True((await svc.UndoAsync(c.CoachB.Id, c.Treino.Id)).NotFound);
        });
        await app.WithDbAsync(async db => Assert.True(await db.WorkoutExecutions.AnyAsync(e => e.ScheduledWorkoutId == c.Treino.Id)));
    }

    [Fact]
    public async Task Avaliacao_SoDepoisDaExecucao_PeloTreinadorQuePrescreveu()
    {
        var c = await CenarioAsync();
        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<WorkoutFeedbackService>();
            var antes = await svc.SaveReviewAsync(c.CoachA.Id, c.Treino.Id, 5, "Boa!");
            Assert.False(antes.Ok);
            Assert.False(antes.NotFound);
        });

        await app.ExecutarDiretoAsync(c.Treino.Id, 8000, 2400);
        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<WorkoutFeedbackService>();
            Assert.True((await svc.SaveReviewAsync(c.CoachB.Id, c.Treino.Id, 2, null)).NotFound);
            Assert.True((await svc.SaveReviewAsync(c.Atleta.Id, c.Treino.Id, 5, null)).NotFound); // atleta não avalia
            Assert.False((await svc.SaveReviewAsync(c.CoachA.Id, c.Treino.Id, 6, null)).Ok);   // nota fora de 1–5
            Assert.True((await svc.SaveReviewAsync(c.CoachA.Id, c.Treino.Id, 4, "Ritmo certinho.")).Ok);
            Assert.True((await svc.SaveReviewAsync(c.CoachA.Id, c.Treino.Id, 5, "Melhor ainda.")).Ok); // regrava
        });
        await app.WithDbAsync(async db =>
        {
            var r = await db.CoachReviews.SingleAsync(x => x.ScheduledWorkoutId == c.Treino.Id);
            Assert.Equal((5, "Melhor ainda.", c.CoachA.Id), (r.Nota, r.ComentarioAvaliacao, r.CoachId));
        });

        var atleta = await app.LoginAsync(c.Atleta.Email!);
        Assert.Contains("Melhor ainda.", await atleta.GetStringAsync(FeedbackRoutes.Detalhe(c.Treino.Id)));
    }

    // ---------- Integração com Notifications e Privacy ----------

    private Task<List<Notification>> NotificacoesAsync(Guid userId, string tipo) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && n.Tipo == tipo).ToListAsync());

    [Fact]
    public async Task Notifica_Registro_Comentario_Avaliacao_EAlerta()
    {
        var c = await CenarioAsync();
        var atleta = await app.LoginAsync(c.Atleta.Email!);
        await atleta.PostFormAsync(FeedbackRoutes.RegistrarTreino(c.Treino.Id), FormRegistro(dor: true));

        var registro = Assert.Single(await NotificacoesAsync(c.CoachA.Id, CnEndurance.Web.Features.Notifications.NotificationTypes.TreinoRegistrado));
        Assert.Equal(FeedbackRoutes.Detalhe(c.Treino.Id), registro.Url);
        Assert.Empty(await NotificacoesAsync(c.CoachB.Id, CnEndurance.Web.Features.Notifications.NotificationTypes.TreinoRegistrado));

        // Dor → alerta para os dois treinadores ativos.
        foreach (var coach in new[] { c.CoachA, c.CoachB })
        {
            var alerta = Assert.Single(await NotificacoesAsync(coach.Id, CnEndurance.Web.Features.Notifications.NotificationTypes.AlertaCarga));
            Assert.Contains("Panturrilha", alerta.Mensagem);
            Assert.Equal(CnEndurance.Web.Features.Load.LoadRoutes.CargaDoAtleta(c.Atleta.Id), alerta.Url);
        }

        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<WorkoutFeedbackService>();
            Assert.True((await svc.AddCommentAsync(c.Atleta.Id, c.Treino.Id, "Doeu no fim.")).Ok);
            Assert.True((await svc.AddCommentAsync(c.CoachA.Id, c.Treino.Id, "Vamos reduzir amanhã.")).Ok);
            Assert.True((await svc.SaveReviewAsync(c.CoachA.Id, c.Treino.Id, 4, "Bom controle.")).Ok);
        });
        Assert.Contains(await NotificacoesAsync(c.CoachA.Id, CnEndurance.Web.Features.Notifications.NotificationTypes.Comentario), n => n.Mensagem == "Doeu no fim.");
        Assert.Contains(await NotificacoesAsync(c.Atleta.Id, CnEndurance.Web.Features.Notifications.NotificationTypes.Comentario), n => n.Mensagem == "Vamos reduzir amanhã.");
        Assert.Contains(await NotificacoesAsync(c.Atleta.Id, CnEndurance.Web.Features.Notifications.NotificationTypes.Avaliacao), n => n.Mensagem.Contains("4/5"));
        Assert.Empty(await NotificacoesAsync(c.CoachB.Id, CnEndurance.Web.Features.Notifications.NotificationTypes.Comentario));
    }

    [Fact]
    public async Task ExclusaoDeConta_ApagaFotosEMiniaturas_DoPrefixoDoAtleta()
    {
        var c = await CenarioAsync();
        var storage = app.Services.GetRequiredService<IFileStorage>();
        await app.WithScopeAsync(sp => sp.GetRequiredService<PhotoService>().AddAsync(c.Atleta.Id, c.Treino.Id, [Upload(TestData.Jpeg(300, 200))]));
        var foto = await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().WorkoutPhotos.AsNoTracking().SingleAsync(p => p.ScheduledWorkoutId == c.Treino.Id));
        // Objeto órfão no prefixo do atleta (ex.: upload que não chegou a gravar a linha no banco).
        var orfao = $"{PhotoService.Prefixo(c.Atleta.Id)}{c.Treino.Id:N}/orfao.jpg";
        await storage.UploadAsync(orfao, new MemoryStream(TestData.Jpeg(10, 10)), "image/jpeg");
        Assert.True(await storage.ExistsAsync(foto.ChaveMiniatura));

        await app.WithScopeAsync(sp => sp.GetRequiredService<CnEndurance.Web.Features.Privacy.IPrivacyService>().DeleteAccountAsync(c.Atleta.Id));

        Assert.False(await storage.ExistsAsync(foto.ChaveArquivo));
        Assert.False(await storage.ExistsAsync(foto.ChaveMiniatura));
        Assert.False(await storage.ExistsAsync(orfao));
        await app.WithDbAsync(async db => Assert.False(await db.WorkoutPhotos.AnyAsync(p => p.Id == foto.Id)));
    }
}
