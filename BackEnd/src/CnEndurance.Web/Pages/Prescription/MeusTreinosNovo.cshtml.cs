using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CnEndurance.Web.Pages.Prescription;

/// <summary>/meus-treinos/novo — o atleta cadastra um treino no próprio calendário (CoachId == AthleteId).</summary>
[Authorize(Policy = Policies.Athlete)]
public class MeusTreinosNovoModel(
    IPrescriptionService prescricao,
    IAthleteZonesService zonas,
    ICurrentUser currentUser) : MeuTreinoPageBase(prescricao, zonas, currentUser)
{
    public async Task<IActionResult> OnGetAsync(string? data)
    {
        if (!await PrepararAsync()) return NotFound();
        Input.Data = Datas.TryLer(data, out var d) ? Datas.Iso(d) : Datas.Iso(Datas.Hoje());
        Input.Passos = TreinoForm.PassosIniciais(Input.Modalidade);
        await MontarAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await PrepararAsync()) return NotFound();
        if (LerFormulario() is { } lido)
        {
            var (data, conteudo) = lido;
            var r = await Prescricao.CriarAsync(Usuario.Id, new RascunhoTreino(Usuario.Id, data, conteudo));
            if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
            if (r.Ok)
            {
                StatusMessage = $"Treino cadastrado para {Datas.Longa(data)}.";
                return VoltarParaLista(data, r.Avisos);
            }
            AdicionarErros(r.Erros);
        }
        await MontarAsync();
        return Page();
    }

    protected override Task<bool> PrepararAsync()
    {
        PrepararAtleta();
        return Task.FromResult(true);
    }
}
