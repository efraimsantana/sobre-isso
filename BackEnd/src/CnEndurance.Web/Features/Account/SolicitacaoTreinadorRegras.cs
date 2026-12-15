using CnEndurance.Web.Domain;

namespace CnEndurance.Web.Features.Account;

/// <summary>Resultado de <see cref="SolicitacaoTreinadorRegras.PodeSolicitar"/>.</summary>
public enum RegraSolicitar { Ok, JaETreinador, EmailNaoConfirmado, JaPendente }

/// <summary>Resultado de <see cref="SolicitacaoTreinadorRegras.PodeDecidir"/>.</summary>
public enum RegraDecidir { Ok, NaoPendente, Autoaprovacao }

/// <summary>
/// Regras puras da solicitação de treinador (docs/PLANO-APROVACAO-TREINADOR.md §2 e §4), sem banco.
/// Pendente não expira; recusa anterior não bloqueia novo pedido (sem carência).
/// </summary>
public static class SolicitacaoTreinadorRegras
{
    public static RegraSolicitar PodeSolicitar(bool ehTreinador, bool emailConfirmado, bool temPendente) =>
        ehTreinador ? RegraSolicitar.JaETreinador
        : !emailConfirmado ? RegraSolicitar.EmailNaoConfirmado
        : temPendente ? RegraSolicitar.JaPendente
        : RegraSolicitar.Ok;

    /// <summary>Só pendentes podem ser decididas, e o admin não decide a própria solicitação.</summary>
    public static RegraDecidir PodeDecidir(StatusSolicitacaoTreinador status, Guid solicitanteId, Guid adminId) =>
        status != StatusSolicitacaoTreinador.Pendente ? RegraDecidir.NaoPendente
        : solicitanteId == adminId ? RegraDecidir.Autoaprovacao
        : RegraDecidir.Ok;
}
