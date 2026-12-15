namespace CnEndurance.Web.Features.Catalog;

public enum ResultadoStatus { Ok, NaoEncontrado, Invalido }

/// <summary>
/// Resultado das operações de catálogo e prescrição. <see cref="ResultadoStatus.NaoEncontrado"/> cobre também
/// "sem permissão" — a página responde 404 para não revelar a existência do recurso (§5).
/// </summary>
public sealed record Resultado<T>(ResultadoStatus Status, T? Valor, IReadOnlyList<string> Erros, IReadOnlyList<string> Avisos)
{
    public bool Ok => Status == ResultadoStatus.Ok;

    public static Resultado<T> Sucesso(T valor, IReadOnlyList<string>? avisos = null) => new(ResultadoStatus.Ok, valor, [], avisos ?? []);
    public static Resultado<T> NaoEncontrado() => new(ResultadoStatus.NaoEncontrado, default, [], []);
    public static Resultado<T> Invalido(params IEnumerable<string> erros) => new(ResultadoStatus.Invalido, default, erros.ToList(), []);
}
