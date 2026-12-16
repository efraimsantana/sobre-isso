using System.Text.RegularExpressions;
using CnEndurance.E2E.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace CnEndurance.E2E;

/// <summary>
/// Ações destrutivas confirmam num &lt;dialog&gt; da página (site.js), não em window.confirm(): navegadores embutidos
/// (link aberto a partir do Strava etc.) recusam o confirm nativo e o "Desfazer envio" não fazia nada.
/// </summary>
[Trait("Category", "E2E")]
public class ConfirmacaoTests
{
    private const string Senha = "SenhaForte123";

    [E2EFact]
    public async Task DesfazerEnvio_ConfirmaNoModal_MesmoComConfirmNativoBloqueado()
    {
        await using var app = await E2EApp.IniciarAsync();
        var coachEmail = $"coach-{Guid.NewGuid():N}@e2e.local";
        var (loteId, treinoIds) = await app.WithScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var db = sp.GetRequiredService<AppDbContext>();
            var coach = new ApplicationUser { UserName = coachEmail, Email = coachEmail, EmailConfirmed = true, Nome = "Carla Nunes", TermosAceitosVersao = "e2e" };
            var atletaEmail = $"atleta-{Guid.NewGuid():N}@e2e.local";
            var atleta = new ApplicationUser { UserName = atletaEmail, Email = atletaEmail, EmailConfirmed = true, Nome = "Ana Corredora", TermosAceitosVersao = "e2e" };
            Assert.True((await users.CreateAsync(coach, Senha)).Succeeded);
            Assert.True((await users.CreateAsync(atleta, Senha)).Succeeded);
            await users.AddToRoleAsync(coach, Roles.Coach);
            await users.AddToRoleAsync(atleta, Roles.Athlete);
            db.CoachProfiles.Add(new CoachProfile { UserId = coach.Id, CodigoConvite = CodigoConvite.Gerar() });
            db.AthleteProfiles.Add(new AthleteProfile { UserId = atleta.Id });
            db.CoachingRelationships.Add(new CoachingRelationship { CoachId = coach.Id, AthleteId = atleta.Id, Status = CoachingStatus.Active });
            var lote = new AssignmentBatch { CoachId = coach.Id, Origem = AssignmentBatchOrigem.Template };
            db.AssignmentBatches.Add(lote);
            var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
            var treinos = new[] { 4, 11 }.Select(d => new ScheduledWorkout
            {
                AthleteId = atleta.Id, CoachId = coach.Id, AssignmentBatchId = lote.Id, Data = hoje.AddDays(d),
                Nome = "Fortalecimento E2E", Tipo = TipoTreino.Fortalecimento,
            }).ToList();
            db.ScheduledWorkouts.AddRange(treinos);
            await db.SaveChangesAsync();
            return (lote.Id, treinos.Select(t => t.Id).ToList());
        });

        using var playwright = await Playwright.CreateAsync();
        await using var browser = await FluxoCompletoTests.AbrirNavegadorAsync(playwright);
        await using var ctx = await browser.NewContextAsync(new BrowserNewContextOptions(playwright.Devices["iPhone 13"]) { BaseURL = app.BaseUrl, Locale = "pt-BR" });
        var page = await ctx.NewPageAsync();
        // Como num webview que não implementa o confirm nativo: qualquer window.confirm() volta false.
        var dialogosNativos = 0;
        page.Dialog += async (_, d) => { dialogosNativos++; await d.DismissAsync(); };

        await page.GotoAsync("/Account/Login");
        await page.FillAsync("#Input_Email", coachEmail);
        await page.FillAsync("#Input_Senha", Senha);
        await page.GetByRole(AriaRole.Button, new() { Name = "Entrar" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/hoje"));

        await page.GotoAsync($"/enviar/lote/{loteId}");
        var modal = page.Locator("dialog.cn-confirm");

        // Cancelar fecha o modal sem enviar.
        await page.GetByRole(AriaRole.Button, new() { Name = "Desfazer envio" }).ClickAsync();
        await Expect(modal).ToBeVisibleAsync();
        await Expect(modal).ToContainTextAsync("Remover os 2 treino(s) ainda não realizados deste envio?");
        await modal.GetByRole(AriaRole.Button, new() { Name = "Cancelar" }).ClickAsync();
        await Expect(modal).ToBeHiddenAsync();
        Assert.Equal(2, await ContarAsync(app, treinoIds));

        // Confirmar no modal desfaz o envio.
        await page.GetByRole(AriaRole.Button, new() { Name = "Desfazer envio" }).ClickAsync();
        await modal.GetByRole(AriaRole.Button, new() { Name = "Desfazer envio" }).ClickAsync();
        await Expect(page.GetByText("Envio desfeito: 2 treino(s) removido(s).")).ToBeVisibleAsync();
        Assert.Equal(0, await ContarAsync(app, treinoIds));
        Assert.Equal(0, dialogosNativos);
    }

    private static Task<int> ContarAsync(E2EApp app, List<Guid> ids) =>
        app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().ScheduledWorkouts.CountAsync(w => ids.Contains(w.Id)));
}
