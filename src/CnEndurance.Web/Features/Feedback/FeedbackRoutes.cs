namespace CnEndurance.Web.Features.Feedback;

/// <summary>Rotas da feature Feedback (para links do calendário, Hoje, painel e notificações).</summary>
public static class FeedbackRoutes
{
    /// <summary>Lista de treinos para registrar (modo atleta, navegação inferior).</summary>
    public const string Registrar = "/registrar";
    /// <summary>Formulário de registro de um treino (atleta dono).</summary>
    public static string RegistrarTreino(Guid workoutId) => $"/registrar/{workoutId}";
    /// <summary>Execução, fotos, conversa e avaliação (atleta dono e treinador que prescreveu).</summary>
    public static string Detalhe(Guid workoutId) => $"/treinos/{workoutId}/execucao";
}
