namespace CnEndurance.Web.Infrastructure;

/// <summary>
/// Rotas principais usadas pela navegação inferior e por links entre features.
/// As páginas placeholder correspondentes já existem em Pages/ — a feature dona substitui o conteúdo.
/// </summary>
public static class AppRoutes
{
    public const string Hoje = "/hoje";                 // Pages/Calendar/Today.cshtml      (Calendar)
    public const string Calendario = "/calendario";     // Pages/Calendar/Index.cshtml      (Calendar)
    public const string Registrar = "/registrar";       // Pages/Feedback/Register.cshtml   (Feedback) — modo atleta
    public const string Atletas = "/atletas";           // Pages/Coaching/Athletes.cshtml   (Coaching) — modo treinador
    public const string Notificacoes = "/notificacoes"; // Pages/Notifications/Index.cshtml (Notifications)
    public const string Perfil = "/perfil";             // Pages/Account/Profile.cshtml     (Account)
    public const string Convite = "/convite";           // /convite/{codigo}                (Coaching)
    public const string AdminTreinadores = "/admin/treinadores"; // Pages/Admin/Treinadores.cshtml (só Admin)
    public static string AdminAlunosTreinador(Guid coachId) => $"{AdminTreinadores}/{coachId}/alunos"; // Pages/Admin/AlunosTreinador.cshtml
    public const string Login = "/Account/Login";
    public const string Cadastro = "/Account/Register";
}
