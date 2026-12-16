using System.Text.RegularExpressions;
using CnEndurance.E2E.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using SkiaSharp;
using static Microsoft.Playwright.Assertions;

namespace CnEndurance.E2E;

/// <summary>
/// Fluxo do MVP no navegador, em viewport de celular (§9): convite do treinador → atleta se cadastra pelo link e
/// solicita → treinador aceita → treinador cria treino por zona no catálogo e envia → atleta vê em /hoje com o pace
/// convertido → registra com foto → treinador avalia.
/// </summary>
[Trait("Category", "E2E")]
public class FluxoCompletoTests
{
    private const string Senha = "SenhaForte123";

    [E2EFact]
    public async Task ConviteAteAvaliacao_NoCelular()
    {
        await using var app = await E2EApp.IniciarAsync();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await AbrirNavegadorAsync(playwright);
        var celular = new BrowserNewContextOptions(playwright.Devices["Pixel 7"]) { BaseURL = app.BaseUrl, Locale = "pt-BR" };

        // Treinador já cadastrado (o cadastro do treinador não faz parte do fluxo).
        var coachEmail = $"coach-{Guid.NewGuid():N}@e2e.local";
        await CriarTreinadorAsync(app, coachEmail, "Carla Nunes");

        await using var ctxCoach = await browser.NewContextAsync(celular);
        var coach = await ctxCoach.NewPageAsync();
        await LoginAsync(coach, coachEmail);

        // 1. Convite: link de /convite.
        await coach.GotoAsync("/convite");
        var link = await coach.Locator("[data-cn-share]").First.GetAttributeAsync("data-cn-share");
        Assert.NotNull(link);
        var caminhoConvite = new Uri(link!).PathAndQuery;

        // 2. Atleta abre o link, cria a conta, confirma o e-mail, entra e solicita.
        await using var ctxAtleta = await browser.NewContextAsync(celular);
        var atleta = await ctxAtleta.NewPageAsync();
        var atletaEmail = $"atleta-{Guid.NewGuid():N}@e2e.local";
        await atleta.GotoAsync(caminhoConvite);
        await Expect(atleta.GetByText("Carla Nunes").First).ToBeVisibleAsync();
        await atleta.GetByRole(AriaRole.Link, new() { Name = "Criar conta" }).ClickAsync();
        await atleta.FillAsync("#Input_Nome", "Ana Corredora");
        await atleta.FillAsync("#Input_Email", atletaEmail);
        await atleta.FillAsync("#Input_Senha", Senha);
        await atleta.FillAsync("#Input_ConfirmarSenha", Senha);
        await atleta.CheckAsync("#Input_AceitoTermos");
        await atleta.CheckAsync("#Input_ConsentimentoDadosSaude");
        await atleta.GetByRole(AriaRole.Button, new() { Name = "Criar conta" }).ClickAsync();
        await atleta.WaitForURLAsync(new Regex("RegisterConfirmation", RegexOptions.IgnoreCase));

        var confirmacao = app.Emails.UltimoPara(atletaEmail)?.Link;
        Assert.NotNull(confirmacao);
        await atleta.GotoAsync(confirmacao!);
        await atleta.Locator("main a.btn-primary", new() { HasText = "Entrar" }).ClickAsync();
        await atleta.FillAsync("#Input_Email", atletaEmail);
        await atleta.FillAsync("#Input_Senha", Senha);
        await atleta.GetByRole(AriaRole.Button, new() { Name = "Entrar" }).ClickAsync();
        await atleta.WaitForURLAsync(new Regex("/convite/", RegexOptions.IgnoreCase));
        await atleta.GetByRole(AriaRole.Button, new() { Name = "Quero treinar com Carla Nunes" }).ClickAsync();
        await Expect(atleta.GetByText("Solicitação enviada!")).ToBeVisibleAsync();

        // 3. Treinador aceita em /atletas.
        await coach.GotoAsync("/atletas");
        await Expect(coach.GetByText("Ana Corredora").First).ToBeVisibleAsync();
        await coach.GetByRole(AriaRole.Button, new() { Name = "Aceitar" }).First.ClickAsync();
        await Expect(coach.GetByText("Solicitação aceita!")).ToBeVisibleAsync();
        var atletaId = await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().Users
            .Where(u => u.Email == atletaEmail).Select(u => u.Id).SingleAsync());

        // Zonas do atleta (pace de limiar 4:30/km) — base para converter "Z3" em pace.
        await coach.GotoAsync($"/atletas/{atletaId}/zonas?editar=true");
        await coach.FillAsync("#Form_PaceLimiar", "4:30");
        await coach.GetByRole(AriaRole.Button, new() { Name = "Salvar zonas" }).ClickAsync();

        // 4. Catálogo: treino por zona (padrão: aquecimento Z1-Z2, corrida Z2, desaquecimento Z1) com a parte principal em Z3.
        var nomeTreino = "Rodagem progressiva E2E";
        await coach.GotoAsync("/catalogo/treino");
        await coach.FillAsync("#Input_Nome", nomeTreino);
        await coach.SelectOptionAsync("#Input_Passos_1__Zona", "Z3");
        await coach.GetByRole(AriaRole.Button, new() { Name = "Criar treino" }).ClickAsync();
        await Expect(coach.GetByText("Treino criado no catálogo.")).ToBeVisibleAsync();

        // Envio para hoje (o atleta registra no mesmo dia).
        var hoje = TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).ToString("yyyy-MM-dd");
        await coach.GotoAsync($"/enviar?atleta={atletaId}");
        var modeloId = await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().WorkoutTemplates
            .Where(t => t.Nome == nomeTreino).Select(t => t.Id).SingleAsync());
        await coach.SelectOptionAsync("select[name=Modelo]", modeloId.ToString());
        await coach.Locator($"#a-{atletaId}").CheckAsync();
        await coach.Locator("input[name=Datas]").First.FillAsync(hoje);
        await coach.Locator("#cn-envio button[formaction*=\"handler=Enviar\"]").First.ClickAsync();
        await Expect(coach.GetByText("Treino enviado!")).ToBeVisibleAsync();
        var treinoId = await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().ScheduledWorkouts
            .Where(w => w.AthleteId == atletaId && w.Nome == nomeTreino).Select(w => w.Id).SingleAsync());

        // 5. Atleta: /hoje mostra o treino com a zona convertida para pace (min/km).
        await atleta.GotoAsync("/hoje");
        await Expect(atleta.GetByText(nomeTreino).First).ToBeVisibleAsync();
        var hojeTexto = await atleta.Locator("main").InnerTextAsync();
        // Limiar 4:30/km → Z3 ≈ 4:46–5:05/km (ZoneResolver); o atleta vê o pace, não só "Z3".
        Assert.Matches(new Regex(@"Z3\s+4:46\s*[–-]\s*5:05/km"), hojeTexto);
        await atleta.ScreenshotAsync(new() { Path = Captura("hoje-atleta.png"), FullPage = true });

        // 6. Registro com foto: primeiro a foto (o envio recarrega a página), depois o formulário.
        await atleta.GotoAsync($"/registrar/{treinoId}");
        await atleta.SetInputFilesAsync("#cn-fb-fotos", new FilePayload { Name = "treino.jpg", MimeType = "image/jpeg", Buffer = Jpeg() });
        await Expect(atleta.GetByText("Foto enviada!")).ToBeVisibleAsync(new() { Timeout = 20_000 });
        await atleta.FillAsync("#Input_Distancia", "8");
        await atleta.FillAsync("#Input_Tempo", "44:00");
        await atleta.Locator("label[for=rpe-6]").ClickAsync();
        await atleta.Locator("label[for=sens-4]").ClickAsync();
        await atleta.GetByRole(AriaRole.Button, new() { Name = "Salvar registro" }).ClickAsync();
        await Expect(atleta.GetByText("Treino registrado!")).ToBeVisibleAsync();

        // 7. Treinador avalia (vê execução e foto).
        await coach.GotoAsync($"/treinos/{treinoId}/execucao");
        await Expect(coach.Locator("#fotos img").First).ToBeVisibleAsync();
        await coach.Locator("label[for=nota-5]").ClickAsync();
        await coach.FillAsync("#cn-fb-av", "Mandou bem, ritmo certinho!");
        await coach.GetByRole(AriaRole.Button, new() { Name = "Salvar avaliação" }).ClickAsync();
        await Expect(coach.GetByText("Avaliação salva.")).ToBeVisibleAsync();
        await coach.ScreenshotAsync(new() { Path = Captura("avaliacao-treinador.png"), FullPage = true });

        await app.WithScopeAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var w = await db.ScheduledWorkouts.AsNoTracking().Include(x => x.Review).Include(x => x.Execution).Include(x => x.Photos)
                .SingleAsync(x => x.Id == treinoId);
            Assert.Equal(WorkoutStatus.Completed, w.Status);
            Assert.Equal(8000, w.Execution!.DistanciaRealM);
            Assert.Single(w.Photos);
            Assert.Equal(5, w.Review!.Nota);
            return 0;
        });
    }

    /// <summary>Chromium do Playwright; se a revisão não estiver instalada, tenta Edge e Chrome do sistema.</summary>
    internal static async Task<IBrowser> AbrirNavegadorAsync(IPlaywright playwright)
    {
        var headless = Environment.GetEnvironmentVariable("CN_E2E_HEADED") != "1";
        var canal = Environment.GetEnvironmentVariable("CN_E2E_CHANNEL");
        var tentativas = canal is { Length: > 0 } ? [canal] : new[] { "", "msedge", "chrome" };
        PlaywrightException? ultimo = null;
        foreach (var c in tentativas)
        {
            try
            {
                return await playwright.Chromium.LaunchAsync(new() { Headless = headless, Channel = c == "" ? null : c });
            }
            catch (PlaywrightException e) { ultimo = e; }
        }
        throw ultimo!;
    }

    private static async Task LoginAsync(IPage page, string email)
    {
        await page.GotoAsync("/Account/Login");
        await page.FillAsync("#Input_Email", email);
        await page.FillAsync("#Input_Senha", Senha);
        await page.GetByRole(AriaRole.Button, new() { Name = "Entrar" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/hoje"));
    }

    private static Task CriarTreinadorAsync(E2EApp app, string email, string nome) => app.WithScopeAsync(async sp =>
    {
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var db = sp.GetRequiredService<AppDbContext>();
        var u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, Nome = nome, TermosAceitosVersao = "e2e" };
        var r = await users.CreateAsync(u, Senha);
        Assert.True(r.Succeeded, string.Join("; ", r.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(u, Roles.Coach);
        db.CoachProfiles.Add(new CoachProfile { UserId = u.Id, CodigoConvite = CodigoConvite.Gerar(), AceitandoAlunos = true });
        await db.SaveChangesAsync();
        return 0;
    });

    private static byte[] Jpeg()
    {
        using var bmp = new SKBitmap(1200, 900);
        using (var canvas = new SKCanvas(bmp)) canvas.Clear(new SKColor(0xFD, 0x56, 0x02));
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Jpeg, 85);
        return data.ToArray();
    }

    private static string Captura(string nome)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "capturas");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, nome);
    }
}
