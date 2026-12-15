namespace CnEndurance.Web.Features.Account;

public static class AccountConstants
{
    /// <summary>Versão dos termos/política vigente gravada em ApplicationUser.TermosAceitosVersao no aceite.</summary>
    public const string TermosVersaoAtual = "2026-12";
}

/// <summary>Papéis escolhidos no cadastro.</summary>
public enum PapelCadastro { Atleta, Treinador, Ambos }
