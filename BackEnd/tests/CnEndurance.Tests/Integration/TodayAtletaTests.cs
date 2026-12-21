using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Features.Prescription;

namespace CnEndurance.Tests.Integration;

/// <summary>Tela Hoje do atleta: resumo da semana corrente (fuso de Brasília), estados vazios e isolamento entre atletas.</summary>
[Collection(AppCollection.Name)]
public class TodayAtletaTests(AppFixture app)
{
    [Fact]
    public async Task ResumoDaSemana_ContaSoOsTreinosDoAtletaNaSemanaCorrente()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var outro = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        await app.VincularAsync(coach.Id, outro.Id);

        var hoje = Datas.Hoje();
        var domingo = Datas.InicioDaSemana(hoje).AddDays(6);
        var feito = await app.CriarTreinoAsync(atleta.Id, coach.Id, hoje, nome: "Rodagem feita RSW", distanciaPlanejadaM: 8000);
        await app.ExecutarDiretoAsync(feito.Id, 8000, 2400);
        await app.CriarTreinoAsync(atleta.Id, atleta.Id, domingo, nome: "Longão próprio RSW", tipo: TipoTreino.Longao, distanciaPlanejadaM: 12000);
        await app.CriarTreinoAsync(atleta.Id, coach.Id, domingo, nome: "Descanso RSW", tipo: TipoTreino.Descanso, distanciaPlanejadaM: null);
        // Fora da semana corrente (segunda seguinte) e de outro atleta: não entram.
        await app.CriarTreinoAsync(atleta.Id, coach.Id, domingo.AddDays(1), nome: "Semana que vem RSW", distanciaPlanejadaM: 30000);
        await app.CriarTreinoAsync(outro.Id, coach.Id, hoje, nome: "Treino do outro RSW", distanciaPlanejadaM: 50000);

        var client = await app.LoginAsync(atleta.Email!);
        var html = await (await client.GetAsync("/hoje")).Content.ReadAsStringAsync();
        Assert.Contains("Sua semana", html);
        Assert.Contains("1 de 2 treinos", html);
        Assert.Contains("8/20 km", html);
        Assert.Contains("aria-valuenow=\"1\"", html);
        Assert.DoesNotContain("Treino do outro RSW", html);

        // O outro atleta vê só o dele.
        var clientOutro = await app.LoginAsync(outro.Email!);
        var htmlOutro = await (await clientOutro.GetAsync("/hoje")).Content.ReadAsStringAsync();
        Assert.Contains("0 de 1 treino", htmlOutro);
        Assert.Contains("0/50 km", htmlOutro);
        Assert.DoesNotContain("Rodagem feita RSW", htmlOutro);
    }

    [Fact]
    public async Task SemTreinoHoje_MostraProximoTreino_AtalhoDoCalendario_EConviteParaProva()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        await app.VincularAsync(coach.Id, atleta.Id);
        var longe = Datas.Hoje().AddDays(20);
        var futuro = await app.CriarTreinoAsync(atleta.Id, coach.Id, longe, nome: "Treino distante EVZ");

        var client = await app.LoginAsync(atleta.Email!);
        var html = await (await client.GetAsync("/hoje")).Content.ReadAsStringAsync();
        Assert.Contains("Descanso também é treino", html);
        Assert.Contains("Próximo treino", html);
        Assert.Contains("Treino distante EVZ", html);
        Assert.Contains($"/calendario?data={Datas.Iso(longe)}", html);
        Assert.Contains("href=\"/calendario\"", html);
        Assert.Contains(MeusTreinosRoutes.Novo(Datas.Hoje()), html);
        Assert.Contains("Tem prova em vista?", html);
        Assert.DoesNotContain("Sua semana", html); // semana sem treino: sem barra
        Assert.DoesNotContain(FeedbackRoutes.RegistrarTreino(futuro.Id), html);
    }

    [Fact]
    public async Task SemNadaAgendado_ExplicaQueOTreinadorVaiEnviar()
    {
        var atleta = await app.CriarUsuarioAsync(Roles.Athlete);
        var client = await app.LoginAsync(atleta.Email!);
        var html = await (await client.GetAsync("/hoje")).Content.ReadAsStringAsync();
        Assert.Contains("Nada agendado por enquanto", html);
        Assert.Contains("href=\"/calendario\"", html);
    }
}
