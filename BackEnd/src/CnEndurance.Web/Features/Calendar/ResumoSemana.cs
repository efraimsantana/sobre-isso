using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Features.Load;

namespace CnEndurance.Web.Features.Calendar;

/// <summary>Dados mínimos de um treino da semana para o resumo da tela Hoje.</summary>
/// <param name="DistanciaPlanejadaM">Estimativa da estrutura (a mesma "≈ 8 km" exibida no cartão), se houver.</param>
/// <param name="DistanciaRealM">Distância registrada na execução, se houver.</param>
/// <param name="DuracaoPlanejadaSeg">Duração estimada da estrutura, se houver (volume do ciclismo).</param>
/// <param name="DuracaoRealSeg">Duração registrada na execução, se houver.</param>
public sealed record TreinoNaSemana(TipoTreino Tipo, Modalidade Modalidade, WorkoutStatus Status, int? DistanciaPlanejadaM, int? DistanciaRealM,
    int? DuracaoPlanejadaSeg = null, int? DuracaoRealSeg = null);

/// <summary>Volume da semana numa modalidade, na medida dela: metros (corrida) ou segundos (ciclismo).</summary>
public sealed record VolumeDaSemana(Modalidade Modalidade, int Planejado, int Feito)
{
    /// <summary>"32/40 km" ou "3:10/4:00".</summary>
    public string Texto(UnidadeDistancia unidade) => VolumeFormatter.Parcial(Modalidade, Feito, Planejado, unidade);
}

/// <summary>
/// Resumo da semana (segunda a domingo) do atleta: "3 de 5 treinos · 24/40 km". As distâncias somam só modalidades com
/// volume em distância (km de bike fica fora); o volume por modalidade está em <see cref="Volumes"/>.
/// </summary>
public sealed record ResumoSemana(DateOnly Inicio, int Planejados, int Concluidos, int DistanciaPlanejadaM, int DistanciaFeitaM)
{
    /// <summary>Um item por modalidade com volume planejado ou feito, na ordem do enum.</summary>
    public IReadOnlyList<VolumeDaSemana> Volumes { get; init; } = [];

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

    /// <summary>
    /// Volume por modalidade: "Corrida 32/40 km · Ciclismo 3:10/4:00". Semana só de corrida fica sem o nome ("24/40 km");
    /// null sem volume (semana vazia ou só de fortalecimento).
    /// </summary>
    public string? TextoVolume(UnidadeDistancia unidade) => Volumes switch
    {
        [] => null,
        [{ Modalidade: Modalidade.Corrida } corrida] => corrida.Texto(unidade),
        _ => string.Join(" · ", Volumes.Select(v => $"{TiposTreino.RotuloModalidade(v.Modalidade)} {v.Texto(unidade)}")),
    };
}

/// <summary>
/// Regra pura do resumo da semana (testada em ResumoSemanaTests). Planejados = treinos da semana, exceto "Descanso"
/// (todos os treinadores e os próprios do atleta); concluídos = Concluído ou Parcial (houve execução). Distância
/// planejada = soma das estimativas; feita = soma do registrado nos concluídos. O volume é separado por modalidade, em
/// distância (corrida) ou tempo (ciclismo); fortalecimento conta só como treino.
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
            DistanciaPlanejadaM: validos.Where(EmDistancia).Sum(t => t.DistanciaPlanejadaM ?? 0),
            DistanciaFeitaM: concluidos.Where(EmDistancia).Sum(t => t.DistanciaRealM ?? 0))
        {
            Volumes = validos.GroupBy(t => t.Modalidade).OrderBy(g => g.Key)
                .Select(g => Volume(g.Key, g.ToList()))
                .OfType<VolumeDaSemana>()
                .Where(v => v.Planejado > 0 || v.Feito > 0)
                .ToList(),
        };
    }

    private static bool EmDistancia(TreinoNaSemana t) => ModalidadeInfo.Volume(t.Modalidade) == TipoVolume.Distancia;

    private static VolumeDaSemana? Volume(Modalidade modalidade, List<TreinoNaSemana> treinos)
    {
        var feitos = treinos.Where(t => Concluido(t.Status));
        return ModalidadeInfo.Volume(modalidade) switch
        {
            TipoVolume.Distancia => new(modalidade, treinos.Sum(t => t.DistanciaPlanejadaM ?? 0), feitos.Sum(t => t.DistanciaRealM ?? 0)),
            TipoVolume.Tempo => new(modalidade, treinos.Sum(t => t.DuracaoPlanejadaSeg ?? 0), feitos.Sum(t => t.DuracaoRealSeg ?? 0)),
            _ => null,
        };
    }
}
