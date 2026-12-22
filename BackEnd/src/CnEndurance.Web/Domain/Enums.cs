namespace CnEndurance.Web.Domain;

// Todos os enums são gravados como texto no banco (ver AppDbContext.ConfigureConventions),
// então acrescentar valores novos não exige migration.

/// <summary>
/// Modalidade esportiva de um treino, zona, plano ou vínculo (§4.0). No MVP só Corrida é habilitada.
/// Fortalecimento (musculação/força) não é de endurance: sem zonas, pace nem distância (docs/PLANO-FORTALECIMENTO.md).
/// </summary>
public enum Modalidade { Corrida, Natacao, Ciclismo, Fortalecimento }

/// <summary>Modalidade de uma prova/objetivo — inclui provas combinadas (§4.4).</summary>
public enum ModalidadeProva { Corrida, Natacao, Ciclismo, Triathlon, Duathlon }

public enum UnidadeDistancia { Km, Milha }

public enum Tema { Sistema, Claro, Escuro }

public enum NivelExperiencia { Iniciante, Intermediario, Avancado, Elite }

public enum Sexo { Feminino, Masculino, Outro, PrefiroNaoInformar }

public enum MetodoFc { PercentualMax, Karvonen, Limiar }

/// <summary>Como o volume semanal de uma modalidade é medido (carga, alerta de volume, resumo da semana).</summary>
public enum TipoVolume { Distancia, Tempo, Nenhum }

public enum CoachingStatus { Pending, Active, Rejected, Cancelled, Ended }

public enum CoachingOrigem { Busca, Convite }

public enum WorkoutStatus { Planned, Completed, Partial, Skipped }

public enum AssignmentBatchOrigem { Template, CopiaSemana }

public enum FonteDados { Manual, Strava }

public enum LoadAlertTipo { AumentoBruscoVolume, AumentoBruscoCarga, DorRelatada, SequenciaNaoRealizados }

public enum GoalTipo { Prova, Objetivo }

public enum GoalPrioridade { A, B, C }

/// <summary>Tipos de treino. Valide contra a modalidade com <see cref="TiposTreino"/>.</summary>
public enum TipoTreino
{
    // Corrida (MVP)
    Rodagem, Regenerativo, Longao, Intervalado, TempoRun, Fartlek, Subida, Prova, Fortalecimento, Descanso,
    // Modalidade Fortalecimento (docs/PLANO-FORTALECIMENTO.md §2.1). Descanso é compartilhado.
    Forca, Hipertrofia, ResistenciaMuscular, Potencia, Core, Mobilidade, Funcional, Prevencao,
    // Ciclismo (docs/PLANO-CICLISMO.md §2.1). Prefixo onde colidiria com tipo de corrida.
    Recuperacao, Endurance, PedalLongo, PedalTempo, SweetSpot, Limiar, Vo2Max, Sprint, ProvaCiclismo,
    // Natação entra na Fase 9 (acrescentar aqui e em TiposTreino.PorModalidade).
}

public static class Roles
{
    public const string Athlete = "Athlete";
    public const string Coach = "Coach";
    /// <summary>Gestão do sistema (aprova treinadores). Concedido só pela configuração Admin:Emails; não é um "modo" de uso.</summary>
    public const string Admin = "Admin";
    /// <summary>Papéis de uso (modos Atleta/Treinador). Admin fica de fora.</summary>
    public static readonly string[] All = [Athlete, Coach];
}

/// <summary>Recurso que pertence a um treinador (catálogo, planos, grupos): só o dono gerencia (§5).</summary>
public interface ICoachOwned
{
    Guid CoachId { get; }
}
