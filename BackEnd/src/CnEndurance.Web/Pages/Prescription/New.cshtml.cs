using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CnEndurance.Web.Pages.Prescription;

/// <summary>/atletas/{athleteId}/treinos/novo — treino avulso (do zero ou a partir de um modelo). Só treinador com vínculo ativo.</summary>
[Authorize(Policy = Policies.Coach)]
public class NewModel(
    IPrescriptionService prescricao,
    ICatalogService catalog,
    ICoachingAccess access,
    IAthleteZonesService zonas,
    ICurrentUser currentUser,
    AppDbContext db) : TreinoAtletaPageBase(zonas, currentUser)
{
    [FromRoute] public Guid AthleteId { get; set; }
    public IReadOnlyList<WorkoutTemplate> Modelos { get; private set; } = [];

    protected override string UrlPassos() => $"{Request.PathBase}{Request.Path}?handler=Passos";

    public async Task<IActionResult> OnGetAsync(string? data, Guid? modelo)
    {
        if (!await PrepararAsync()) return NotFound();
        Input.Data = Datas.TryLer(data, out var d) ? Datas.Iso(d) : Datas.Iso(Datas.Hoje().AddDays(1));
        if (modelo is Guid id)
        {
            var t = await catalog.ObterAsync(Usuario.Id, id);
            if (t is null) return NotFound();
            Input.PreencherDe(t.Nome, t.Tipo, t.Descricao, t.Estrutura, Usuario.Unidade, t.Modalidade);
            Input.TemplateId = t.Id;
        }
        else
        {
            Input.Passos = TreinoForm.PassosIniciais(Input.Modalidade);
        }
        await MontarAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await PrepararAsync()) return NotFound();
        if (LerFormulario() is { } lido)
        {
            var (data, conteudo) = lido;
            Guid? templateId = Input.TemplateId is Guid tid && await catalog.ObterAsync(Usuario.Id, tid) is not null ? tid : null;
            var r = await prescricao.CriarAsync(Usuario.Id, new RascunhoTreino(AthleteId, data, conteudo, templateId, Input.Nota));
            if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
            if (r.Ok)
            {
                StatusMessage = $"Treino criado para {Datas.Longa(data)}.";
                return VoltarParaLista(data, r.Avisos);
            }
            AdicionarErros(r.Erros);
        }
        await MontarAsync();
        return Page();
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
            msgs = (await prescricao.ConflitosAsync(Usuario.Id, [AthleteId], [d])).Select(c => c.Mensagem).Distinct().ToList();
        return Partial("_Conflitos", msgs);
    }

    private async Task<bool> PrepararAsync()
    {
        AtletaId = AthleteId;
        if (!await access.IsActiveCoachOfAsync(Usuario.Id, AthleteId)) return false;
        NomeAtleta = await ConsultasTreinador.NomeAsync(db, AthleteId) ?? "";
        return true;
    }

    private async Task MontarAsync()
    {
        Modelos = await catalog.ListarAsync(Usuario.Id, new FiltroCatalogo());
        Editor = await EditorAsync();
        if (Datas.TryLer(Input.Data, out var d))
            Conflitos = (await prescricao.ConflitosAsync(Usuario.Id, [AthleteId], [d])).Select(c => c.Mensagem).Distinct().ToList();
    }
}
