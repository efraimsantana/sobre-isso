using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CnEndurance.Web.Pages.Prescription;

/// <summary>Base das telas de treino de um atleta (novo / editar): editor de passos com prévia nas zonas do atleta.</summary>
public abstract class TreinoAtletaPageBase(IAthleteZonesService zonas, ICurrentUser currentUser) : PageModel
{
    public const string Prefixo = "Input.Passos";

    [BindProperty] public PrescricaoForm Input { get; set; } = new();
    [TempData] public string? StatusMessage { get; set; }

    public Guid AtletaId { get; protected set; }
    public string NomeAtleta { get; protected set; } = "";
    public EditorPassosView Editor { get; protected set; } = null!;
    public bool SomenteLeitura { get; protected set; }
    public IReadOnlyList<string> Conflitos { get; protected set; } = [];

    /// <summary>Treino cadastrado pelo próprio atleta (telas "Meus treinos"): sem nota do treinador, textos na 2ª pessoa.</summary>
    public virtual bool TreinoProprio => false;

    protected ICurrentUser Usuario => currentUser;

    /// <summary>URL do handler htmx "Passos" desta página.</summary>
    protected abstract string UrlPassos();

    protected async Task<EditorPassosView> EditorAsync(string? acao = null, string? caminho = null, TipoPasso? tipo = null, bool processar = false)
    {
        var refs = await zonas.ObterAsync(AtletaId, Input.Modalidade); // zonas de bike e de corrida são separadas
        var modelo = await zonas.ModeloDoTreinadorAsync(currentUser.Id);
        EstruturaView Previa(EstruturaTreino e) => WorkoutStructureRenderer.Montar(e, refs, modelo, currentUser.Unidade, modalidade: Input.Modalidade);
        return processar
            ? EditorPassos.Processar(Input, Prefixo, currentUser.Unidade, UrlPassos(), acao, caminho, tipo, Previa)
            : EditorPassos.Montar(Input, Prefixo, currentUser.Unidade, UrlPassos(), Previa);
    }

    /// <summary>Lê data e conteúdo do formulário; erros vão para o ModelState.</summary>
    protected (DateOnly Data, ConteudoTreino Conteudo)? LerFormulario()
    {
        var erros = new List<string>();
        if (!Datas.TryLer(Input.Data, out var data)) erros.Add("Escolha a data do treino.");
        var estrutura = Input.Estrutura(currentUser.Unidade, erros);
        foreach (var e in erros) ModelState.AddModelError(string.Empty, e);
        if (erros.Count > 0) return null;
        return (data, new ConteudoTreino(Input.Nome ?? "", Input.Tipo, Input.Descricao, estrutura, Input.Modalidade));
    }

    protected void AdicionarErros(IEnumerable<string> erros)
    {
        foreach (var e in erros) ModelState.AddModelError(string.Empty, e);
    }

    protected virtual IActionResult VoltarParaLista(DateOnly data, IReadOnlyList<string> avisos)
    {
        if (avisos.Count > 0) TempData["Avisos"] = string.Join("\n", avisos);
        return RedirectToPage("/Prescription/Workouts", new { athleteId = AtletaId, de = Datas.Iso(Datas.InicioDaSemana(data)) });
    }
}
