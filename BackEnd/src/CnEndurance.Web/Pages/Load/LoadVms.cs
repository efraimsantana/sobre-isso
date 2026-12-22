using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;
using CnEndurance.Web.Features.Load;
using CnEndurance.Web.Infrastructure;

namespace CnEndurance.Web.Pages.Load;

public sealed record LoadChartsVm(IReadOnlyList<WeeklyLoad> Semanas, UnidadeDistancia Unidade, Modalidade Modalidade, DateOnly Hoje)
{
    /// <summary>Volume em horas (ciclismo); senão em distância.</summary>
    public bool EmTempo => ModalidadeInfo.Volume(Modalidade) == TipoVolume.Tempo;

    /// <summary>Medida do gráfico de volume: "h", "km" ou "mi".</summary>
    public string Sufixo => EmTempo ? "h" : UnitFormatter.Sufixo(Unidade);

    /// <summary>Valor na escala do gráfico: horas ou distância na unidade de quem vê.</summary>
    public double Escala(int medida) => EmTempo ? medida / 3600.0 : UnitFormatter.MetrosParaUnidade(medida, Unidade);

    /// <summary>Valor do gráfico (escala) em texto, sem sufixo: "3:10" ou "32,5".</summary>
    public string TextoEscala(double valor) =>
        EmTempo ? VolumeFormatter.Horas((int)Math.Round(valor * 3600)) : valor.ToString("0.#", UnitFormatter.Cultura);

    /// <summary>Volume com sufixo: "3:10 h" ou "32,0 km".</summary>
    public string Texto(int medida) => VolumeFormatter.Formatar(Modalidade, medida, Unidade);
}

/// <summary>Seletores da tela de carga: modalidade (só quando há mais de uma com volume) e período.</summary>
public sealed record LoadFiltrosVm(int Semanas, Modalidade Modalidade, IReadOnlyList<Modalidade> Modalidades)
{
    /// <summary>Habilitadas com volume semanal. Fortalecimento fica de fora (entra só em sessões, tempo e sRPE).</summary>
    public static IReadOnlyList<Modalidade> ComVolume(IModalidades modalidades) =>
        modalidades.Habilitadas.Where(m => ModalidadeInfo.Volume(m) != TipoVolume.Nenhum).ToList();

    /// <summary>A pedida, se disponível; senão a primeira com volume no período (atleta só de bike abre em ciclismo); senão a primeira.</summary>
    public static Modalidade Escolher(Modalidade? pedida, IReadOnlyList<Modalidade> disponiveis, IReadOnlyList<WeeklyLoad> semanas)
    {
        if (pedida is Modalidade p && disponiveis.Contains(p)) return p;
        foreach (var m in disponiveis)
            if (semanas.Any(s => s.MedidaPlanejada(m) > 0 || s.MedidaReal(m) > 0)) return m;
        return disponiveis.FirstOrDefault();
    }

    public string Url(int semanas, Modalidade modalidade) =>
        Modalidades.Count > 1 ? $"?semanas={semanas}&modalidade={modalidade}" : $"?semanas={semanas}";
}

public sealed record LoadAlertsPanelVm(IReadOnlyList<LoadAlertView> Alertas, bool MostrarAtleta);
