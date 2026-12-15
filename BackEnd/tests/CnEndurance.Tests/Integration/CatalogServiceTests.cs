using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using Microsoft.Extensions.DependencyInjection;

namespace CnEndurance.Tests.Integration;

[Collection(AppCollection.Name)]
public class CatalogServiceTests(AppFixture app)
{
    private Task<T> Com<T>(Func<ICatalogService, Task<T>> f) => app.WithScopeAsync(sp => f(sp.GetRequiredService<ICatalogService>()));

    private static EstruturaTreino Rodagem(int seg) => new()
    {
        Passos = [new() { Tipo = TipoPasso.Corrida, Duracao = new() { Tipo = TipoDuracao.Tempo, Valor = seg }, Alvo = new() { Tipo = TipoAlvo.Pace, Min = 300, Max = 300 } }],
    };

    [Fact]
    public async Task Crud_ComEstimativa_TagsEArquivar_SoODono()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var outro = await app.CriarUsuarioAsync(Roles.Coach);

        var r = await Com(s => s.CriarAsync(coach.Id, new TemplateInput("  Rodagem 30'  ", TipoTreino.Rodagem, null, Rodagem(1800), ["Base", "#base", "leve"])));
        Assert.True(r.Ok);
        var t = r.Valor!;
        Assert.Equal("Rodagem 30'", t.Nome);
        Assert.Equal(6000, t.DistanciaEstimadaM);
        Assert.Equal(1800, t.DuracaoEstimadaSeg);
        Assert.Equal(["base", "leve"], t.Tags);

        Assert.Contains(await Com(s => s.ListarAsync(coach.Id, new FiltroCatalogo(Tag: "leve"))), x => x.Id == t.Id);
        Assert.Contains(await Com(s => s.ListarAsync(coach.Id, new FiltroCatalogo(Busca: "rodag"))), x => x.Id == t.Id);
        Assert.Empty(await Com(s => s.ListarAsync(outro.Id, new FiltroCatalogo())));

        // Outro treinador não vê, edita, duplica nem arquiva.
        Assert.Null(await Com(s => s.ObterAsync(outro.Id, t.Id)));
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.AtualizarAsync(outro.Id, t.Id, new TemplateInput("x", TipoTreino.Rodagem, null, Rodagem(60), [])))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.DuplicarAsync(outro.Id, t.Id))).Status);
        Assert.Equal(ResultadoStatus.NaoEncontrado, (await Com(s => s.ArquivarAsync(outro.Id, t.Id, true))).Status);

        var u = await Com(s => s.AtualizarAsync(coach.Id, t.Id, new TemplateInput("Rodagem 40'", TipoTreino.Rodagem, null, Rodagem(2400), [])));
        Assert.Equal(8000, u.Valor!.DistanciaEstimadaM);

        var dup = await Com(s => s.DuplicarAsync(coach.Id, t.Id));
        Assert.Equal("Rodagem 40' (cópia)", dup.Valor!.Nome);

        Assert.True((await Com(s => s.ArquivarAsync(coach.Id, t.Id, true))).Ok);
        Assert.DoesNotContain(await Com(s => s.ListarAsync(coach.Id, new FiltroCatalogo())), x => x.Id == t.Id);
        Assert.Contains(await Com(s => s.ListarAsync(coach.Id, new FiltroCatalogo(Arquivados: true))), x => x.Id == t.Id);
    }

    [Fact]
    public async Task Validacao_NomeTipoEstrutura()
    {
        var coach = await app.CriarUsuarioAsync(Roles.Coach);
        var r = await Com(s => s.CriarAsync(coach.Id, new TemplateInput("", TipoTreino.Rodagem, null,
            new EstruturaTreino { Passos = [new() { Tipo = TipoPasso.Repeticao, Vezes = 0 }] }, [], Modalidade.Natacao)));
        Assert.Equal(ResultadoStatus.Invalido, r.Status);
        Assert.Contains(r.Erros, e => e.Contains("nome"));
        Assert.Contains(r.Erros, e => e.Contains("modalidade"));
        Assert.Contains(r.Erros, e => e.StartsWith("Passo 1"));
    }
}
