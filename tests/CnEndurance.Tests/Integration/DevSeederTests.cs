using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

/// <summary>Seed de desenvolvimento: cria treinador e atleta de teste vinculados, entra com a senha documentada e é idempotente.</summary>
[Collection(AppCollection.Name)]
public class DevSeederTests(AppFixture app)
{
    [Fact]
    public async Task Semear_CriaUsuariosVinculados_E_RodarDeNovoNaoDuplica()
    {
        await app.WithScopeAsync(sp => sp.GetRequiredService<DevSeeder>().SemearAsync());
        await app.WithScopeAsync(sp => sp.GetRequiredService<DevSeeder>().SemearAsync());

        await app.WithDbAsync(async db =>
        {
            var treinador = await db.Users.Include(u => u.CoachProfile).SingleAsync(u => u.Email == DevSeeder.TreinadorEmail);
            var atleta = await db.Users.Include(u => u.AthleteProfile).SingleAsync(u => u.Email == DevSeeder.AtletaEmail);
            Assert.True(treinador.EmailConfirmed);
            Assert.True(atleta.EmailConfirmed);
            Assert.NotNull(treinador.CoachProfile);
            Assert.NotNull(atleta.AthleteProfile);
            Assert.NotNull(atleta.ConsentimentoDadosSaudeEm);

            var vinculos = await db.CoachingRelationships
                .Where(r => r.CoachId == treinador.Id && r.AthleteId == atleta.Id).ToListAsync();
            Assert.Equal(CoachingStatus.Active, Assert.Single(vinculos).Status);
        });

        var coach = await app.LoginAsync(DevSeeder.TreinadorEmail, DevSeeder.Senha);
        var atletas = await coach.GetAsync("/atletas");
        Assert.Equal(HttpStatusCode.OK, atletas.StatusCode);
        Assert.Contains("Atleta Teste", await atletas.Content.ReadAsStringAsync());

        var atl = await app.LoginAsync(DevSeeder.AtletaEmail, DevSeeder.Senha);
        Assert.Equal(HttpStatusCode.OK, (await atl.GetAsync("/hoje")).StatusCode);
    }
}
