using System.Net;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Prescription;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Tests.Integration;

/// <summary>Regressões encontradas no fechamento do MVP.</summary>
public partial class PrescriptionPagesTests
{
    [Fact]
    public async Task EditarTreino_MudandoConteudoEData_GeraUmaUnicaNotificacao()
    {
        var (coach, atleta, client) = await CenarioAsync();
        var dia = Datas.Hoje().AddDays(3);
        var novoUrl = $"/atletas/{atleta.Id}/treinos/novo";
        var nome = "Edição " + Guid.NewGuid().ToString("N")[..6];
        var campos = CamposTemplate(nome).Where(c => c.Key != "Input.Tags").ToList();
        campos.Add(new("Input.Data", Datas.Iso(dia)));
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, novoUrl, novoUrl, campos)).StatusCode);

        Guid id = default;
        int antes = 0;
        await app.WithDbAsync(async db =>
        {
            id = await db.ScheduledWorkouts.Where(w => w.AthleteId == atleta.Id && w.Nome == nome).Select(w => w.Id).SingleAsync();
            antes = await db.Notifications.CountAsync(n => n.UserId == atleta.Id);
        });

        var url = $"/treinos/{id}/editar";
        var camposEdit = CamposTemplate(nome + " v2").Where(c => c.Key != "Input.Tags").ToList();
        camposEdit.Add(new("Input.Data", Datas.Iso(dia.AddDays(2))));
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, url, url, camposEdit)).StatusCode);

        await app.WithDbAsync(async db =>
        {
            var w = await db.ScheduledWorkouts.AsNoTracking().SingleAsync(x => x.Id == id);
            Assert.Equal(nome + " v2", w.Nome);
            Assert.Equal(dia.AddDays(2), w.Data);
            var novas = await db.Notifications.AsNoTracking().Where(n => n.UserId == atleta.Id)
                .OrderBy(n => n.CriadoEm).Skip(antes).ToListAsync();
            var n = Assert.Single(novas);
            Assert.Equal("Treino alterado", n.Titulo);
            Assert.Contains(dia.AddDays(2).ToString("dd/MM"), n.Mensagem);
        });
        _ = coach;
    }
}
