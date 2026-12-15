using System.Security.Cryptography;

namespace CnEndurance.Web.Domain;

/// <summary>Gera o código do link de convite do treinador (/convite/{codigo}). Sem caracteres ambíguos.</summary>
public static class CodigoConvite
{
    private const string Alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Gerar(int tamanho = 8) => RandomNumberGenerator.GetString(Alfabeto, tamanho);
}
