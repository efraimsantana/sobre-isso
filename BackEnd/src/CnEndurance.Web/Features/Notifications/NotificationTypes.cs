namespace CnEndurance.Web.Features.Notifications;

/// <summary>
/// Tipos de notificação (gravados em <c>Notification.Tipo</c>). Use estas constantes ao chamar
/// <see cref="INotificationService.NotifyAsync"/> — o ícone da central é escolhido pelo tipo.
/// </summary>
public static class NotificationTypes
{
    /// <summary>Treinador prescreveu treino(s) para o atleta (Prescription/Plans).</summary>
    public const string NovoTreino = "NovoTreino";
    /// <summary>Lembrete do treino de amanhã (job diário desta feature).</summary>
    public const string LembreteTreino = "LembreteTreino";
    /// <summary>Atleta registrou a execução → treinador que prescreveu (Feedback).</summary>
    public const string TreinoRegistrado = "TreinoRegistrado";
    /// <summary>Novo comentário na conversa do treino → a outra parte (Feedback).</summary>
    public const string Comentario = "Comentario";
    /// <summary>Treinador avaliou o treino → atleta (Feedback).</summary>
    public const string Avaliacao = "Avaliacao";
    /// <summary>Atleta pediu vínculo → treinador (Coaching).</summary>
    public const string SolicitacaoVinculo = "SolicitacaoVinculo";
    /// <summary>Treinador aceitou o vínculo → atleta (Coaching).</summary>
    public const string VinculoAceito = "VinculoAceito";
    /// <summary>Vínculo encerrado (por uma das partes ou exclusão de conta) → a outra parte.</summary>
    public const string VinculoEncerrado = "VinculoEncerrado";
    /// <summary>Alerta de carga/dor → todos os treinadores ativos do atleta (Load).</summary>
    public const string AlertaCarga = "AlertaCarga";
    /// <summary>Usuário pediu para ser treinador → todos os admins (Account).</summary>
    public const string SolicitacaoTreinador = "SolicitacaoTreinador";
    /// <summary>Admin aprovou a solicitação de treinador → solicitante (Account).</summary>
    public const string TreinadorAprovado = "TreinadorAprovado";
    /// <summary>Admin recusou a solicitação de treinador → solicitante, com o motivo (Account).</summary>
    public const string TreinadorRecusado = "TreinadorRecusado";

    public static readonly string[] Todos =
        [NovoTreino, LembreteTreino, TreinoRegistrado, Comentario, Avaliacao, SolicitacaoVinculo, VinculoAceito, VinculoEncerrado, AlertaCarga,
         SolicitacaoTreinador, TreinadorAprovado, TreinadorRecusado];

    /// <summary>Ícone (Bootstrap Icons) por tipo.</summary>
    public static string Icone(string tipo) => tipo switch
    {
        NovoTreino => "bi-calendar-plus",
        LembreteTreino => "bi-alarm",
        TreinoRegistrado => "bi-check2-circle",
        Comentario => "bi-chat-dots",
        Avaliacao => "bi-star",
        SolicitacaoVinculo => "bi-person-plus",
        VinculoAceito => "bi-people",
        VinculoEncerrado => "bi-person-dash",
        AlertaCarga => "bi-exclamation-triangle",
        SolicitacaoTreinador => "bi-person-badge",
        TreinadorAprovado => "bi-patch-check",
        TreinadorRecusado => "bi-x-circle",
        _ => "bi-bell",
    };

    /// <summary>
    /// Classe de cor do ícone por tipo (DESIGN.md): só os tipos com sentido de status ganham cor;
    /// o resto fica neutro, para o laranja continuar escasso na central.
    /// </summary>
    public static string? TomIcone(string tipo) => tipo switch
    {
        AlertaCarga => "cn-ico-atencao",
        TreinoRegistrado or VinculoAceito or TreinadorAprovado => "cn-ico-ok",
        _ => null,
    };
}
