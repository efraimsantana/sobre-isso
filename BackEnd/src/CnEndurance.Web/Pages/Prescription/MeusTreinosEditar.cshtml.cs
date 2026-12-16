using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CnEndurance.Web.Pages.Prescription;

/// <summary>
/// /meus-treinos/{id}/editar — editar, remarcar ou excluir um treino cadastrado pelo próprio atleta.
/// Treino enviado pelo treinador ou de outro usuário → 404.
/// </summary>
[Authorize(Policy = Policies.Athlete)]
public class MeusTreinosEditarModel(
    IPrescriptionService prescricao,
    IAthleteZonesService zonas,
    ICurrentUser currentUser) : MeuTreinoPageBase(prescricao, zonas, currentUser)
{
    [FromRoute] public Guid Id { get; set; }
    public ScheduledWorkout Treino { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await PrepararAsync()) return NotFound();
        Input.PreencherDe(Treino.Nome, Treino.Tipo, Treino.Descricao, Treino.Estrutura, Usuario.Unidade);
        Input.Data = Datas.Iso(Treino.Data);
        await MontarAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await PrepararAsync()) return NotFound();
        if (LerFormulario() is { } lido)
        {
            var (data, conteudo) = lido;
            var r = await Prescricao.CustomizarAsync(Usuario.Id, Id, conteudo with { Modalidade = Treino.Modalidade }, null, data);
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
        var r = await Prescricao.ExcluirAsync(Usuario.Id, Id);
        if (r.Status == ResultadoStatus.NaoEncontrado) return NotFound();
        StatusMessage = r.Ok ? "Treino excluído." : "Erro: " + string.Join(" ", r.Erros);
        return VoltarParaLista(Treino.Data, []);
    }

    /// <summary>Só treino próprio do atleta logado (o serviço também libera ao treinador os treinos que ele prescreveu).</summary>
    protected override async Task<bool> PrepararAsync()
    {
        var t = await Prescricao.ObterParaEdicaoAsync(Usuario.Id, Id);
        if (t is null || !t.CriadoPeloAtleta || t.AthleteId != Usuario.Id) return false;
        Treino = t;
        PrepararAtleta();
        SomenteLeitura = t.Status != WorkoutStatus.Planned;
        return true;
    }
}
