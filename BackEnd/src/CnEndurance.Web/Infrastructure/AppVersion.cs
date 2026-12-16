using System.Reflection;

namespace CnEndurance.Web.Infrastructure;

/// <summary>
/// Versão do sistema, lida do assembly (<c>&lt;Version&gt;</c> do .csproj). O SDK acrescenta "+&lt;commit&gt;" à
/// versão informacional quando compila dentro de um repositório git; aqui ela é separada em <see cref="Atual"/> e
/// <see cref="Commit"/>.
/// </summary>
public static class AppVersion
{
    private static readonly string Informacional =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(AppVersion).Assembly.GetName().Version?.ToString(3)
        ?? "0.0.0";

    /// <summary>Versão SemVer, ex.: "0.3.0".</summary>
    public static string Atual { get; } = Informacional.Split('+')[0];

    /// <summary>Commit curto (7 caracteres) da build, quando disponível.</summary>
    public static string? Commit { get; } = Informacional.Split('+') is [_, var sha, ..] && sha.Length > 0
        ? sha[..Math.Min(7, sha.Length)]
        : null;

    /// <summary>Texto para exibição, ex.: "v0.3.0".</summary>
    public static string Exibicao => $"v{Atual}";
}
