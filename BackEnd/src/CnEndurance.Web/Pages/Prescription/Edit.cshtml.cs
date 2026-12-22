using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CnEndurance.Web.Pages.Prescription;

/// <summary>/treinos/{id}/editar — customizar a cópia de um atleta (só o treinador que prescreveu, com vínculo ativo; senão 404).</summary>
[Authorize(Policy = Policies.Coach)]
public class EditModel(
    IPrescriptionService prescricao,
    IAthleteZonesService zonas,
    ICurrentUser currentUser,
    AppDbContext db) : TreinoAtletaPageBase(zonas, currentUser)
{
    [FromRoute] public Guid Id { get; set; }
    public ScheduledWorkout Treino { get; private set; } = null!;

    protected override string UrlPassos() => $"{Request.PathBase}{Request.Path}?handler=Passos";

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await PrepararAsync()) return NotFound();
        Input.PreencherDe(Treino.Nome, Treino.Tipo, Treino.Descricao, Treino.Estrutura, Usuario.Unidade, Treino.Modalidade);
        Input.Data = Datas.Iso(Treino.Data);
        Input.Nota = Treino.NotaDoTreinador;
        await MontarAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await PrepararAsync()) return NotFound();
        if (LerFormulario() is { } lido)
        {
            var (data, conteudo) = lido;
            // Conteúdo e data numa só operação: o atleta recebe uma única notificação "Treino alterado".
            var r = await prescricao.CustomizarAsync(Usuario.Id, Id, conteudo, Input.Nota, data);
            if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
            if (r.Ok)
            {
                StatusMessage = "Treino atualizado.";
                return VoltarParaLista(data, r.Avisos);
            }
            AdicionarErros(r.Erros);
        }
        await MontarAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostExcluirAsync()
    {
        if (!await PrepararAsync()) return NotFound();
        var r = await prescricao.ExcluirAsync(Usuario.Id, Id);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        StatusMessage = r.Ok ? "Treino excluído." : "Erro: " + string.Join(" ", r.Erros);
        return VoltarParaLista(Treino.Data, []);
    }

    public async Task<IActionResult> OnPostPassosAsync(string? acao, string? caminho, TipoPasso? tipo)
    {
        if (!await PrepararAsync()) return NotFound();
        return Partial("/Pages/Catalog/_EditorPassos.cshtml", await EditorAsync(acao, caminho, tipo, processar: true));
    }

    public async Task<IActionResult> OnGetConflitosAsync([FromQuery(Name = "Input.Data")] string? data)
    {
        if (!await PrepararAsync()) return NotFound();
        IReadOnlyList<string> msgs = [];
        if (Datas.TryLer(data, out var d))
            msgs = (await prescricao.ConflitosAsync(Usuario.Id, [AtletaId], [d])).Select(c => c.Mensagem).Distinct().ToList();
        return Partial("_Conflitos", msgs);
    }

    private async Task<bool> PrepararAsync()
    {
        var t = await prescricao.ObterParaEdicaoAsync(Usuario.Id, Id);
        if (t is null) return false;
        Treino = t;
        AtletaId = t.AthleteId;
        SomenteLeitura = t.Status != WorkoutStatus.Planned;
        NomeAtleta = await ConsultasTreinador.NomeAsync(db, t.AthleteId) ?? "";
        return true;
    }

    private async Task MontarAsync()
    {
        Editor = await EditorAsync();
        if (Datas.TryLer(Input.Data, out var d))
            Conflitos = (await prescricao.ConflitosAsync(Usuario.Id, [AtletaId], [d])).Select(c => c.Mensagem).Distinct().ToList();
    }
}
