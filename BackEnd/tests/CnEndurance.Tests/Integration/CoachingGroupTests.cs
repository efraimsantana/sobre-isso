using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Coaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Grupos: CRUD, membros só com vínculo ativo, saída ao encerrar vínculo e filtro em /atletas.</summary>
[Collection(AppCollection.Name)]
public class CoachingGroupTests(AppFixture app)
{
    [Fact]
    public async Task Crud_Membros_E_Filtro()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var a1 = await app.CriarUsuarioAsync(Roles.Athlete);
        var a2 = await app.CriarUsuarioAsync(Roles.Athlete);
        var semVinculo = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, a1.Id);
        await app.VincularAsync(coach.Id, a2.Id);
        var cli = await app.LoginAsync(coach.Email!);

        // Criar.
        var criar = await cli.PostFormAsync("/grupos", new() { ["Input.Nome"] = "Turma da manhã", ["Input.Cor"] = "#22c55e" });
        Assert.Equal(HttpStatusCode.Redirect, criar.StatusCode);
        var grupo = await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().AthleteGroups.AsNoTracking().SingleAsync(g => g.CoachId == coach.Id));
        Assert.Equal("#22C55E", grupo.Cor);
        // A mensagem de sucesso (TempData) chega como toast na região do layout, não como alerta na página.
        var aposCriar = await cli.GetStringAsync(criar.Headers.Location!.ToString());
        Assert.Contains("cn-toast-sucesso", aposCriar);
        Assert.Contains("criado. Agora adicione os atletas.", aposCriar);
        Assert.DoesNotContain("alert-success", aposCriar);

        // Adicionar via htmx (devolve só o bloco de membros).
        var req = new HttpRequestMessage(HttpMethod.Post, $"/grupos/{grupo.Id}?handler=Adicionar");
        var token = await TokenAsync(cli, $"/grupos/{grupo.Id}");
        req.Headers.Add("HX-Request", "true");
        req.Headers.Add("RequestVerificationToken", token);
        req.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["athleteId"] = a1.Id.ToString() });
        var add = await cli.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        var parcial = await add.Content.ReadAsStringAsync();
        Assert.Contains("grupo-membros", parcial);
        Assert.DoesNotContain("<html", parcial);
        // Toast de confirmação no HX-Trigger (acentos escapados: cabeçalho só ASCII).
        Assert.Contains("cn:toast", add.Headers.GetValues("HX-Trigger").Single());

        // Atleta sem vínculo não entra (404).
        var semV = await cli.PostComTokenAsync($"/grupos/{grupo.Id}", $"/grupos/{grupo.Id}?handler=Adicionar",
            new() { ["athleteId"] = semVinculo.Id.ToString() });
        Assert.Equal(HttpStatusCode.NotFound, semV.StatusCode);

        // Filtro por grupo em /atletas.
        var filtrado = await cli.GetStringAsync($"/atletas?grupo={grupo.Id}");
        Assert.Contains($"/atletas/{a1.Id}", filtrado);
        Assert.DoesNotContain($"/atletas/{a2.Id}", filtrado);
        var todos = await cli.GetStringAsync("/atletas");
        Assert.Contains($"/atletas/{a2.Id}", todos);

        // Editar.
        await cli.PostFormAsync($"/grupos/{grupo.Id}", new() { ["Input.Nome"] = "Turma 6h", ["Input.Cor"] = "#3B82F6" });
        Assert.Equal("Turma 6h", (await app.WithScopeAsync(sp => sp.GetRequiredService<AppDbContext>().AthleteGroups.AsNoTracking().SingleAsync(g => g.Id == grupo.Id))).Nome);

        // Remover membro (sem htmx → redirect).
        var rem = await cli.PostComTokenAsync($"/grupos/{grupo.Id}", $"/grupos/{grupo.Id}?handler=Remover", new() { ["athleteId"] = a1.Id.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, rem.StatusCode);
        await app.WithDbAsync(async db => Assert.False(await db.AthleteGroupMembers.AnyAsync(m => m.GroupId == grupo.Id)));

        // Excluir.
        var exc = await cli.PostComTokenAsync($"/grupos/{grupo.Id}", $"/grupos/{grupo.Id}?handler=Excluir");
        Assert.Equal(HttpStatusCode.Redirect, exc.StatusCode);
        await app.WithDbAsync(async db => Assert.False(await db.AthleteGroups.AnyAsync(g => g.Id == grupo.Id)));
        // Vínculos continuam.
        Assert.Equal(CoachingStatus.Active, (await app.VinculoAsync(coach.Id, a1.Id))!.Status);
    }

    [Fact]
    public async Task EncerrarVinculo_TiraAtletaDosGruposDoTreinador_MasNaoDosDeOutro()
    {
        var coachA = await app.CriarUsuarioAsync(Roles.Coach);
        var coachB = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var relA = await app.VincularAsync(coachA.Id, atleta.Id);
        await app.VincularAsync(coachB.Id, atleta.Id);

        Guid gA1 = default, gA2 = default, gB = default;
        await app.WithScopeAsync(async sp =>
        {
            var svc = sp.GetRequiredService<GrupoService>();
            gA1 = (await svc.CriarAsync(coachA.Id, "A1", null, null)).Id;
            gA2 = (await svc.CriarAsync(coachA.Id, "A2", null, null)).Id;
            gB = (await svc.CriarAsync(coachB.Id, "B", null, null)).Id;
            Assert.Equal(GrupoService.MembroResultado.Ok, await svc.AdicionarAsync(coachA.Id, gA1, atleta.Id));
            Assert.Equal(GrupoService.MembroResultado.Ok, await svc.AdicionarAsync(coachA.Id, gA2, atleta.Id));
            Assert.Equal(GrupoService.MembroResultado.JaMembro, await svc.AdicionarAsync(coachA.Id, gA2, atleta.Id));
            Assert.Equal(GrupoService.MembroResultado.Ok, await svc.AdicionarAsync(coachB.Id, gB, atleta.Id));
            // Treinador A não mexe no grupo de B.
            Assert.Equal(GrupoService.MembroResultado.GrupoNaoEncontrado, await svc.AdicionarAsync(coachA.Id, gB, atleta.Id));
        });

        // Treinador A encerra pela ficha.
        var cliA = await app.LoginAsync(coachA.Email!);
        var resp = await cliA.PostComTokenAsync($"/atletas/{atleta.Id}", $"/atletas/{atleta.Id}?handler=Encerrar",
            new() { ["vinculoId"] = relA.Id.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

        await app.WithDbAsync(async db =>
        {
            Assert.False(await db.AthleteGroupMembers.AnyAsync(m => m.AthleteId == atleta.Id && (m.GroupId == gA1 || m.GroupId == gA2)));
            Assert.True(await db.AthleteGroupMembers.AnyAsync(m => m.AthleteId == atleta.Id && m.GroupId == gB));
        });
        Assert.Equal(CoachingStatus.Ended, (await app.VinculoAsync(coachA.Id, atleta.Id))!.Status);
        Assert.Equal(CoachingStatus.Active, (await app.VinculoAsync(coachB.Id, atleta.Id))!.Status);
    }

    private static async Task<string> TokenAsync(HttpClient cli, string url)
    {
        var html = await cli.GetStringAsync(url);
        var m = System.Text.RegularExpressions.Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }
}
