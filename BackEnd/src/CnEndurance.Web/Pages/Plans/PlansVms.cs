using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Plans;
using CnEndurance.Web.Features.Prescription;

namespace CnEndurance.Web.Pages.Plans;

/// <summary>Célula da grade do plano (semana × dia), trocada via htmx.</summary>
public sealed record PlanCellVm(Guid PlanId, int Semana, DayOfWeek Dia, IReadOnlyList<TrainingPlanItem> Itens, UnidadeDistancia Unidade)
{
    public string ElementId => $"cel-{Semana}-{(int)Dia}";
    public string Url(string handler, string? extra = null) =>
        $"/planos/{PlanId}?handler={handler}&semana={Semana}&dia={(int)Dia}{extra}";
}

/// <summary>Formulário "adicionar treino" dentro da célula.</summary>
public sealed record PlanItemFormVm(
    PlanCellVm Celula,
    IReadOnlyList<WorkoutTemplate> Modelos,
    ItemAvulsoForm Avulso,
    IReadOnlyList<string> Erros,
    string Origem = "modelo");

/// <summary>Seleção de atletas e grupos (aplicar plano, copiar semana).</summary>
public sealed record DestinatariosVm(
    IReadOnlyList<ConsultasTreinador.AtletaOpcao> Atletas,
    IReadOnlyList<ConsultasTreinador.GrupoOpcao> Grupos,
    IReadOnlyCollection<Guid> AtletasMarcados,
    IReadOnlyCollection<Guid> GruposMarcados,
    string? Dica = null);
