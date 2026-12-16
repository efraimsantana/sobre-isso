using CnEndurance.Web.Domain;

namespace CnEndurance.Web.Features.Prescription;

/// <summary>Conteúdo de um treino (o que é copiado no snapshot, §4.7 a).</summary>
public sealed record ConteudoTreino(
    string Nome,
    TipoTreino Tipo,
    string? Descricao,
    EstruturaTreino Estrutura,
    Modalidade Modalidade = Modalidade.Corrida)
{
    public static ConteudoTreino De(WorkoutTemplate t) => new(t.Nome, t.Tipo, t.Descricao, t.Estrutura, t.Modalidade);
    public static ConteudoTreino De(ScheduledWorkout w) => new(w.Nome, w.Tipo, w.Descricao, w.Estrutura, w.Modalidade);
    public static ConteudoTreino De(TrainingPlanItem i) => new(i.Nome, i.Tipo, i.Descricao, i.Estrutura, i.Modalidade);
}

/// <summary>
/// Um treino a criar para um atleta numa data. É a unidade do núcleo <see cref="IPrescriptionService.PrescreverAsync"/>:
/// envio de modelo, treino avulso, cópia de semana e aplicação de plano (Fase 3) montam listas de rascunhos.
/// </summary>
/// <param name="TemplateId">Modelo de origem (só referência; o conteúdo é copiado).</param>
/// <param name="PlanAssignmentId">Aplicação de plano de origem (Fase 3).</param>
public sealed record RascunhoTreino(
    Guid AthleteId,
    DateOnly Data,
    ConteudoTreino Conteudo,
    Guid? TemplateId = null,
    string? NotaDoTreinador = null,
    Guid? PlanAssignmentId = null);

/// <summary>Registro de envio em massa a criar junto com os treinos (permite desfazer).</summary>
public sealed record OrigemLote(AssignmentBatchOrigem Origem, DestinatariosEnvio Destinatarios, Guid? TemplateId = null);

/// <summary>Pedido da tela "Enviar treino": modelo → atletas e/ou grupos → datas.</summary>
public sealed record PedidoEnvio(
    Guid TemplateId,
    IReadOnlyList<Guid> AtletaIds,
    IReadOnlyList<Guid> GrupoIds,
    IReadOnlyList<DateOnly> Datas,
    string? NotaDoTreinador = null);

/// <summary>Treino de OUTRO treinador no mesmo dia (aviso, não bloqueia — §4.7 d).</summary>
/// <param name="DoAtleta">Treino cadastrado pelo próprio atleta (CoachId == AthleteId).</param>
public sealed record ConflitoDia(Guid AthleteId, DateOnly Data, Guid WorkoutId, TipoTreino Tipo, string NomeTreinador, bool DoAtleta = false)
{
    public string Mensagem => DoAtleta
        ? $"O atleta já cadastrou {TiposTreino.Rotulo(Tipo)} por conta própria neste dia ({Data:dd/MM})."
        : $"Já existe {TiposTreino.Rotulo(Tipo)} de {NomeTreinador} neste dia ({Data:dd/MM}).";
}

public sealed record PreviaAtleta(Guid AthleteId, string Nome, EstruturaView Estrutura, IReadOnlyList<ConflitoDia> Conflitos);

public sealed record PreviaEnvio(WorkoutTemplate Modelo, IReadOnlyList<DateOnly> Datas, IReadOnlyList<PreviaAtleta> Atletas)
{
    public int TotalTreinos => Atletas.Count * Datas.Count;
}

public sealed record DesfazerResultado(int Removidos, int Mantidos);

/// <summary>Treino na lista de um atleta. <see cref="Proprio"/> = false → treino de outro treinador: mostrar só o resumo.</summary>
/// <param name="TemExecucao">O atleta já registrou a execução (detalhe em FeedbackRoutes.Detalhe, só para o treinador que prescreveu).</param>
public sealed record TreinoListado(ScheduledWorkout Treino, bool Proprio, string NomeTreinador, string CorTreinador, bool TemExecucao = false);

public sealed record LoteResumo(AssignmentBatch Lote, string? NomeModelo, int Treinos, int Planejados)
{
    public string Titulo => LoteTitulo.De(Lote, NomeModelo);
}

public sealed record LoteDetalhe(AssignmentBatch Lote, string? NomeModelo, IReadOnlyList<(ScheduledWorkout Treino, string NomeAtleta)> Treinos)
{
    /// <summary>"Cópia de semana 12/05–18/05" (semana de destino) para cópias; nome do modelo para envios.</summary>
    public string Titulo => LoteTitulo.De(Lote, NomeModelo, Treinos.Count > 0 ? Treinos.Min(t => t.Treino.Data) : null);
}

/// <summary>Título de um lote conforme a origem (envio de modelo ou cópia de semana).</summary>
public static class LoteTitulo
{
    public static string De(AssignmentBatch lote, string? nomeModelo, DateOnly? primeiraData = null)
    {
        if (lote.Origem != AssignmentBatchOrigem.CopiaSemana) return nomeModelo ?? "Envio";
        if (primeiraData is not DateOnly d) return "Cópia de semana";
        var inicio = Datas.InicioDaSemana(d);
        return $"Cópia de semana {inicio:dd/MM}–{inicio.AddDays(6):dd/MM}";
    }
}
