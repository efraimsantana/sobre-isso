using CnEndurance.Web.Domain;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Infrastructure;

/// <summary>Modalidades habilitadas (§2, §4.0). MVP: ["Corrida"]. Configuração: Modalidades:Habilitadas.</summary>
public class ModalidadesOptions
{
    public const string Section = "Modalidades";
    public List<Modalidade> Habilitadas { get; set; } = [];
}

/// <summary>Valide toda criação/edição de treino, zona ou plano por aqui.</summary>
public interface IModalidades
{
    IReadOnlyList<Modalidade> Habilitadas { get; }
    bool EstaHabilitada(Modalidade modalidade);
    /// <summary>Modalidade habilitada e tipo de treino compatível (§9: Tipo × Modalidade).</summary>
    bool TipoValido(Modalidade modalidade, TipoTreino tipo);
}

public sealed class Modalidades(IOptions<ModalidadesOptions> options) : IModalidades
{
    public IReadOnlyList<Modalidade> Habilitadas { get; } =
        options.Value.Habilitadas is { Count: > 0 } h ? h.Distinct().ToList() : [Modalidade.Corrida];

    public bool EstaHabilitada(Modalidade modalidade) => Habilitadas.Contains(modalidade);

    public bool TipoValido(Modalidade modalidade, TipoTreino tipo) =>
        EstaHabilitada(modalidade) && TiposTreino.EhValido(modalidade, tipo);
}
