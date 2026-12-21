using System.Text.RegularExpressions;
using CnEndurance.E2E.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace CnEndurance.E2E;

/// <summary>
/// Experiência de PWA (js/pwa.js + sw.js): faixa "Você está offline" ao perder a rede e nas páginas servidas do
/// cache, toast "Conexão de volta." ao voltar, e puxar para atualizar no app instalado.
/// </summary>
[Trait("Category", "E2E")]
public class PwaOfflineTests
{
    private const string Senha = "SenhaForte123";
    private const string TreinoDeHoje = "Rodagem do cache";
    private const string TextoOffline = "Você está offline — mostrando dados salvos.";

    [E2EFact]
    public async Task Sem_rede_mostra_a_faixa_e_paginas_do_cache_e_ao_voltar_avisa()
    {
        await using var app = await E2EApp.IniciarAsync();
        var email = await CriarAtletaAsync(app);

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await FluxoCompletoTests.AbrirNavegadorAsync(playwright);
        await using var ctx = await browser.NewContextAsync(new BrowserNewContextOptions(playwright.Devices["Pixel 7"]) { BaseURL = app.BaseUrl, Locale = "pt-BR" });
        var page = await ctx.NewPageAsync();
        await LoginAsync(page, email);

        // O sw.js assume a página e, na próxima visita, guarda /hoje no cache.
        await page.WaitForFunctionAsync("() => !!navigator.serviceWorker && !!navigator.serviceWorker.controller");
        await page.ReloadAsync();
        var faixa = page.Locator("#cn-offline");
        await Expect(faixa).ToBeEmptyAsync();

        // Perdeu a rede: a faixa aparece na hora.
        await ctx.SetOfflineAsync(true);
        await Expect(faixa).ToHaveTextAsync(TextoOffline);
        await Expect(faixa).ToHaveAttributeAsync("role", "status");

        // Recarregar sem rede: o sw.js serve a cópia marcada e a faixa já vem ligada.
        await page.ReloadAsync();
        await Expect(page.Locator("html[data-cn-do-cache]")).ToHaveCountAsync(1);
        await Expect(faixa).ToHaveTextAsync(TextoOffline);

        // Calendário visto antes com rede: sem rede, a página e os treinos (JSON do FullCalendar) vêm do cache.
        await ctx.SetOfflineAsync(false);
        await page.GotoAsync("/calendario");
        await Expect(page.Locator("#cn-calendar").GetByText(TreinoDeHoje)).ToBeVisibleAsync();
        await ctx.SetOfflineAsync(true);
        await page.ReloadAsync();
        await Expect(page.Locator("html[data-cn-do-cache]")).ToHaveCountAsync(1);
        await Expect(page.Locator("#cn-calendar").GetByText(TreinoDeHoje)).ToBeVisibleAsync();
        await Expect(page.Locator("#cn-offline")).ToHaveTextAsync(TextoOffline);

        // Página que não está no cache: cai na página Offline, também com a faixa.
        await page.GotoAsync("/perfil");
        await Expect(page.GetByText("Sem sinal por aqui")).ToBeVisibleAsync();
        await Expect(page.Locator("#cn-offline")).ToHaveTextAsync(TextoOffline);

        // Voltou: a faixa some e o toast curto avisa.
        await page.GoBackAsync();
        await Expect(page.Locator("#cn-offline")).ToHaveTextAsync(TextoOffline);
        await ctx.SetOfflineAsync(false);
        await Expect(page.Locator("#cn-offline")).ToBeEmptyAsync(new() { Timeout = 15000 });
        await Expect(page.Locator(".cn-toast", new() { HasText = "Conexão de volta." })).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task Puxar_no_topo_recarrega_hoje_no_app_instalado()
    {
        await using var app = await E2EApp.IniciarAsync();
        var email = await CriarAtletaAsync(app);

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await FluxoCompletoTests.AbrirNavegadorAsync(playwright);
        await using var ctx = await browser.NewContextAsync(new BrowserNewContextOptions(playwright.Devices["iPhone 13"]) { BaseURL = app.BaseUrl, Locale = "pt-BR" });
        var page = await ctx.NewPageAsync();
        await LoginAsync(page, email);

        // Fora do app instalado não há gesto próprio (o navegador já tem o dele).
        Assert.Equal(0, await page.Locator(".cn-ptr-ind").CountAsync());

        // App instalado no iPhone: navigator.standalone = true.
        await ctx.AddInitScriptAsync("Object.defineProperty(navigator, 'standalone', { get: () => true });");
        await page.ReloadAsync();
        await Expect(page.Locator(".cn-ptr-ind")).ToHaveCountAsync(1);
        await page.EvaluateAsync("() => { window.cnMarca = 1; }");
        var cdp = await ctx.NewCDPSessionAsync(page);

        // Arrastar para cima é rolagem: não recarrega.
        await ArrastarAsync(cdp, 400, 150);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.cnMarca"));
        await page.EvaluateAsync("() => window.scrollTo(0, 0)");

        // Puxar pouco: o indicador volta e nada recarrega.
        await ArrastarAsync(cdp, 200, 260);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.cnMarca"));

        // Puxar além do limite: recarrega a página.
        var recarregou = new TaskCompletionSource();
        page.Load += (_, _) => recarregou.TrySetResult();
        await ArrastarAsync(cdp, 200, 520);
        await recarregou.Task.WaitAsync(TimeSpan.FromSeconds(15));
        await page.WaitForURLAsync(new Regex("/hoje"));
        Assert.Null(await page.EvaluateAsync<int?>("() => window.cnMarca ?? null"));
    }

    private static async Task ArrastarAsync(ICDPSession cdp, int deY, int ateY)
    {
        Dictionary<string, object> Toque(int y) => new() { ["x"] = 195, ["y"] = y };
        await cdp.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = "touchStart", ["touchPoints"] = new[] { Toque(deY) } });
        var passos = 12;
        for (var i = 1; i <= passos; i++)
        {
            var y = deY + (ateY - deY) * i / passos;
            await cdp.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = "touchMove", ["touchPoints"] = new[] { Toque(y) } });
        }
        await cdp.SendAsync("Input.dispatchTouchEvent", new() { ["type"] = "touchEnd", ["touchPoints"] = Array.Empty<object>() });
    }

    private static async Task LoginAsync(IPage page, string email)
    {
        await page.GotoAsync("/Account/Login");
        await page.FillAsync("#Input_Email", email);
        await page.FillAsync("#Input_Senha", Senha);
        await page.GetByRole(AriaRole.Button, new() { Name = "Entrar" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/hoje"));
    }

    private static Task<string> CriarAtletaAsync(E2EApp app) => app.WithScopeAsync(async sp =>
    {
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var db = sp.GetRequiredService<AppDbContext>();
        var email = $"atleta-{Guid.NewGuid():N}@e2e.local";
        var u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, Nome = "Ana Corredora", TermosAceitosVersao = "e2e" };
        Assert.True((await users.CreateAsync(u, Senha)).Succeeded);
        await users.AddToRoleAsync(u, Roles.Athlete);
        db.AthleteProfiles.Add(new AthleteProfile { UserId = u.Id });
        // Treino próprio de hoje (CoachId == AthleteId): dá conteúdo para o calendário guardado no cache.
        db.ScheduledWorkouts.Add(new ScheduledWorkout
        {
            AthleteId = u.Id, CoachId = u.Id, Data = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3)),
            Nome = TreinoDeHoje, Tipo = TipoTreino.Rodagem,
        });
        await db.SaveChangesAsync();
        return email;
    });
}
