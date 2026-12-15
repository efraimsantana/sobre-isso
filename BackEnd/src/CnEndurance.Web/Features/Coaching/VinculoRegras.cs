using CnEndurance.Web.Domain;

namespace CnEndurance.Web.Features.Coaching;

/// <summary>Ação sobre um vínculo / solicitação (§4.1).</summary>
public enum AcaoVinculo { Aceitar, Recusar, Cancelar, Encerrar }

/// <summary>Quem está agindo sobre o vínculo.</summary>
public enum LadoVinculo { Atleta, Treinador }

/// <summary>
/// Regras puras do ciclo de vida do vínculo (sem banco — testáveis em unidade):
/// Pending → Active (treinador aceita) | Rejected (treinador recusa) | Cancelled (atleta cancela);
/// Active → Ended (qualquer um dos dois encerra). Os demais estados são finais.
/// </summary>
public static class VinculoRegras
{
    public static bool PodeAplicar(CoachingStatus atual, AcaoVinculo acao, LadoVinculo lado) => (atual, acao, lado) switch
    {
        (CoachingStatus.Pending, AcaoVinculo.Aceitar, LadoVinculo.Treinador) => true,
        (CoachingStatus.Pending, AcaoVinculo.Recusar, LadoVinculo.Treinador) => true,
        (CoachingStatus.Pending, AcaoVinculo.Cancelar, LadoVinculo.Atleta) => true,
        (CoachingStatus.Active, AcaoVinculo.Encerrar, _) => true,
        _ => false,
    };

    public static CoachingStatus NovoStatus(AcaoVinculo acao) => acao switch
    {
        AcaoVinculo.Aceitar => CoachingStatus.Active,
        AcaoVinculo.Recusar => CoachingStatus.Rejected,
        AcaoVinculo.Cancelar => CoachingStatus.Cancelled,
        AcaoVinculo.Encerrar => CoachingStatus.Ended,
        _ => throw new ArgumentOutOfRangeException(nameof(acao)),
    };

    /// <summary>Aplica a transição e carimba as datas. Lança se a transição não for permitida.</summary>
    public static void Aplicar(CoachingRelationship rel, AcaoVinculo acao, LadoVinculo lado, DateTime agoraUtc)
    {
        if (!PodeAplicar(rel.Status, acao, lado))
            throw new InvalidOperationException($"Transição inválida: {rel.Status} --{acao}/{lado}-->");
        rel.Status = NovoStatus(acao);
        switch (acao)
        {
            case AcaoVinculo.Aceitar or AcaoVinculo.Recusar or AcaoVinculo.Cancelar:
                rel.RespondidoEm = agoraUtc;
                break;
            case AcaoVinculo.Encerrar:
                rel.EncerradoEm = agoraUtc;
                break;
        }
    }

    /// <summary>Status que ocupam o índice único parcial (um por par atleta–treinador).</summary>
    public static bool EstaAberto(CoachingStatus s) => s is CoachingStatus.Pending or CoachingStatus.Active;

    /// <summary>Limpa e limita textos livres da solicitação.</summary>
    public static string? Normalizar(string? texto, int max)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var t = texto.Trim();
        return t.Length > max ? t[..max] : t;
    }

    public const int FocoMax = 100;
    public const int MensagemMax = 1000;

    public static string Rotulo(CoachingStatus s) => s switch
    {
        CoachingStatus.Pending => "Aguardando resposta",
        CoachingStatus.Active => "Ativo",
        CoachingStatus.Rejected => "Recusada",
        CoachingStatus.Cancelled => "Cancelada",
        CoachingStatus.Ended => "Encerrado",
        _ => s.ToString(),
    };
}
