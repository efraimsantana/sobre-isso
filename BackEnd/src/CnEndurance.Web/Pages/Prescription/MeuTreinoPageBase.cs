using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;

namespace CnEndurance.Web.Pages.Prescription;

/// <summary>
/// Base de /meus-treinos/novo e /meus-treinos/{id}/editar: o atleta cadastra treinos no próprio calendário
/// (CoachId == AthleteId) usando o mesmo editor das telas do treinador, sem modelo do catálogo nem nota do treinador.
/// </summary>
public abstract class MeuTreinoPageBase(IPrescriptionService prescricao, IAthleteZonesService zonas, ICurrentUser currentUser)
    : TreinoAtletaPageBase(zonas, currentUser)
{
    public override bool TreinoProprio => true;

    protected IPrescriptionService Prescricao => prescricao;

    protected override string UrlPassos() => $"{Request.PathBase}{Request.Path}?handler=Passos";

    protected override IActionResult VoltarParaLista(DateOnly data, IReadOnlyList<string> avisos)
    {
        if (avisos.Count > 0) TempData["Avisos"] = string.Join("\n", avisos);
        return Redirect($"{MeusTreinosRoutes.Lista}?de={Datas.Iso(Datas.InicioDaSemana(data))}");
    }

    public async Task<IActionResult> OnPostPassosAsync(string? acao, string? caminho, TipoPasso? tipo)
    {
        if (!await PrepararAsync()) return NotFound();
        return Partial("/Pages/Catalog/_EditorPassos.cshtml", await EditorAsync(acao, caminho, tipo, processar: true));
    }

    public async Task<IActionResult> OnGetConflitosAsync([FromQuery(Name = "Input.Data")] string? data)
    {
        if (!await PrepararAsync()) return NotFound();
        return Partial("_Conflitos", Datas.TryLer(data, out var d) ? await ConflitosDoDiaAsync(d) : []);
    }

    /// <summary>Carrega o contexto da página; false → 404.</summary>
    protected abstract Task<bool> PrepararAsync();

    /// <summary>Treinos do(s) treinador(es) no mesmo dia (aviso, não bloqueia).</summary>
    protected async Task<IReadOnlyList<string>> ConflitosDoDiaAsync(DateOnly d) =>
        (await prescricao.ConflitosAsync(Usuario.Id, [Usuario.Id], [d])).Select(c => c.Mensagem).Distinct().ToList();

    protected async Task MontarAsync()
    {
        Editor = await EditorAsync();
        if (Datas.TryLer(Input.Data, out var d)) Conflitos = await ConflitosDoDiaAsync(d);
    }

    protected void PrepararAtleta()
    {
        AtletaId = Usuario.Id;
        NomeAtleta = Usuario.Nome ?? "";
    }
}
