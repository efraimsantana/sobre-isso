using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Load;

namespace CnEndurance.Web.Pages.Load;

public sealed record LoadChartsVm(IReadOnlyList<WeeklyLoad> Semanas, UnidadeDistancia Unidade, Modalidade Modalidade, DateOnly Hoje);

public sealed record LoadAlertsPanelVm(IReadOnlyList<LoadAlertView> Alertas, bool MostrarAtleta);
