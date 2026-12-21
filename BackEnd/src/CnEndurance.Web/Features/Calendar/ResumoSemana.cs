using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;

namespace CnEndurance.Web.Features.Calendar;

/// <summary>Dados mínimos de um treino da semana para o resumo da tela Hoje.</summary>
/// <param name="DistanciaPlanejadaM">Estimativa da estrutura (a mesma "≈ 8 km" exibida no cartão), se houver.</param>
/// <param name="DistanciaRealM">Distância registrada na execução, se houver.</param>
public sealed record TreinoNaSemana(TipoTreino Tipo, Modalidade Modalidade, WorkoutStatus Status, int? DistanciaPlanejadaM, int? DistanciaRealM);

/// <summary>Resumo da semana (segunda a domingo) do atleta: "3 de 5 treinos · 24/40 km".</summary>
public sealed record ResumoSemana(DateOnly Inicio, int Planejados, int Concluidos, int DistanciaPlanejadaM, int DistanciaFeitaM)
{
    public DateOnly Fim => Inicio.AddDays(6);

    /// <summary>Nenhum treino (fora descanso) na semana: a tela não mostra a barra.</summary>
    public bool Vazia => Planejados == 0;

    /// <summary>Há volume em distância para mostrar (semana só de fortalecimento não tem).</summary>
    public bool TemDistancia => DistanciaPlanejadaM > 0 || DistanciaFeitaM > 0;

    /// <summary>Treinos concluídos sobre planejados, 0–100 (largura da barra).</summary>
    public int Percentual => Planejados == 0 ? 0 : Math.Min(100, Concluidos * 100 / Planejados);

    public string TextoTreinos => $"{Concluidos} de {Planejados} {(Planejados == 1 ? "treino" : "treinos")}";

    /// <summary>"24/40 km" na unidade de quem vê; null sem volume em distância.</summary>
    public string? TextoDistancia(UnidadeDistancia unidade) =>
        TemDistancia ? UnitFormatter.FormatarDistanciaParcial(DistanciaFeitaM, DistanciaPlanejadaM, unidade) : null;
}

/// <summary>
/// Regra pura do resumo da semana (testada em ResumoSemanaTests). Planejados = treinos da semana, exceto "Descanso"
/// (todos os treinadores e os próprios do atleta); concluídos = Concluído ou Parcial (houve execução). Distância
/// planejada = soma das estimativas; feita = soma do registrado nos concluídos. Só modalidades medidas em distância
/// entram no volume (fortalecimento conta só como treino).
/// </summary>
public static class ResumoSemanaRegras
{
    public static bool Concluido(WorkoutStatus status) => status is WorkoutStatus.Completed or WorkoutStatus.Partial;

    public static ResumoSemana Calcular(DateOnly inicioSemana, IEnumerable<TreinoNaSemana> treinos)
    {
        var validos = treinos.Where(t => t.Tipo != TipoTreino.Descanso).ToList();
        var concluidos = validos.Where(t => Concluido(t.Status)).ToList();
        return new ResumoSemana(
            inicioSemana,
            Planejados: validos.Count,
            Concluidos: concluidos.Count,
            DistanciaPlanejadaM: validos.Where(t => ModalidadeInfo.TemDistancia(t.Modalidade)).Sum(t => t.DistanciaPlanejadaM ?? 0),
            DistanciaFeitaM: concluidos.Where(t => ModalidadeInfo.TemDistancia(t.Modalidade)).Sum(t => t.DistanciaRealM ?? 0));
    }
}
