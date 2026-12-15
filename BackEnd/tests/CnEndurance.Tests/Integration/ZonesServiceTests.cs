using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Zones;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

[Collection(AppCollection.Name)]
public class ZonesServiceTests(AppFixture app)
{
    private Task<T> Com<T>(Func<IAthleteZonesService, Task<T>> f) => app.WithScopeAsync(sp => f(sp.GetRequiredService<IAthleteZonesService>()));

    [Fact]
    public async Task AtletaETreinadorAtivoEditam_RegistraQuem_OutrosNao()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var semVinculo = await app.CriarUsuarioAsync(Roles.Coach);
        var outroAtleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);

        var r1 = await Com(s => s.SalvarAsync(atleta.Id, atleta.Id, new ZonasInput(300, 165, null, null, MetodoFc.Limiar, null)));
        Assert.True(r1.Ok);
        Assert.Equal(atleta.Id, (await Com(s => s.ObterAsync(atleta.Id)))!.AtualizadoPorId);

        var r2 = await Com(s => s.SalvarAsync(atleta.Id, coach.Id, new ZonasInput(285, 168, 190, 50, MetodoFc.Karvonen, null)));
        Assert.True(r2.Ok);
        var z = (await Com(s => s.ObterAsync(atleta.Id)))!;
        Assert.Equal(coach.Id, z.AtualizadoPorId);
        Assert.Equal(285, z.PaceLimiarSegKm);
        Assert.Equal(MetodoFc.Karvonen, z.MetodoFc);

        Assert.False((await Com(s => s.SalvarAsync(atleta.Id, semVinculo.Id, new ZonasInput(200, null, null, null, MetodoFc.Limiar, null)))).Permitido);
        Assert.False((await Com(s => s.SalvarAsync(atleta.Id, outroAtleta.Id, new ZonasInput(200, null, null, null, MetodoFc.Limiar, null)))).Permitido);

        var invalido = await Com(s => s.SalvarAsync(atleta.Id, atleta.Id, new ZonasInput(50, null, null, null, MetodoFc.Limiar, null)));
        Assert.True(invalido.Permitido);
        Assert.NotEmpty(invalido.Erros);
        Assert.Equal(285, (await Com(s => s.ObterAsync(atleta.Id)))!.PaceLimiarSegKm);
    }

    [Fact]
    public async Task ModeloDoTreinador_SalvarERestaurar_EUsadoPeloAtletaComUmTreinador()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var modelo = ModeloZonas.Padrao();
        modelo.Zonas[3].Nome = "Limiar (meu)";

        Assert.Empty(await Com(s => s.SalvarModeloAsync(coach.Id, modelo)));
        Assert.Equal("Limiar (meu)", (await Com(s => s.ModeloDoTreinadorAsync(coach.Id)))!.Zonas[3].Nome);
        Assert.Equal("Limiar (meu)", (await Com(s => s.ModeloParaAtletaAsync(atleta.Id)))!.Zonas[3].Nome);

        // Com dois treinadores ativos, o atleta vê o padrão (cada treino usa o modelo de quem prescreveu).
        var coach2 = await app.CriarUsuarioAsync(Roles.Coach);
        await app.VincularAsync(coach2.Id, atleta.Id);
        Assert.Null(await Com(s => s.ModeloParaAtletaAsync(atleta.Id)));

        Assert.Empty(await Com(s => s.SalvarModeloAsync(coach.Id, null)));
        Assert.Null(await Com(s => s.ModeloDoTreinadorAsync(coach.Id)));
    }
}
