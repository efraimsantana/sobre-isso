using CnEndurance.Web.Infrastructure;

namespace CnEndurance.Web.Features.Prescription;

/// <summary>Rotas dos treinos cadastrados pelo próprio atleta (CoachId == AthleteId). Papel Atleta.</summary>
public static class MeusTreinosRoutes
{
    /// <summary>Lista dos treinos próprios (com os do treinador só para leitura).</summary>
    public const string Lista = "/meus-treinos";

    /// <summary>Cadastrar treino próprio; <paramref name="data"/> preenche o dia (clique no calendário / Hoje).</summary>
    public static string Novo(DateOnly? data = null) =>
        data is DateOnly d ? $"/meus-treinos/novo?data={Datas.Iso(d)}" : "/meus-treinos/novo";

    /// <summary>Editar / remarcar / excluir um treino próprio. Treino do treinador → 404.</summary>
    public static string Editar(Guid id) => $"/meus-treinos/{id}/editar";
}
