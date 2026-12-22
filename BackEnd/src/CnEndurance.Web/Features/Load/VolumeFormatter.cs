using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;

namespace CnEndurance.Web.Features.Load;

/// <summary>Volume semanal na medida da modalidade: distância (corrida) ou horas (ciclismo). Usado na carga e no resumo da tela Hoje.</summary>
public static class VolumeFormatter
{
    /// <summary>Segundos em h:mm, arredondado ao minuto: 11400 → "3:10", 2700 → "0:45".</summary>
    public static string Horas(int segundos)
    {
        var minutos = (int)Math.Round(Math.Max(0, segundos) / 60.0, MidpointRounding.AwayFromZero);
        return $"{minutos / 60}:{minutos % 60:00}";
    }

    /// <summary>"32,0 km" (valor em metros) ou "3:10 h" (valor em segundos).</summary>
    public static string Formatar(Modalidade modalidade, int valor, UnidadeDistancia unidade) =>
        ModalidadeInfo.Volume(modalidade) == TipoVolume.Tempo ? $"{Horas(valor)} h" : UnitFormatter.FormatarDistancia(valor, unidade);

    /// <summary>Realizado sobre planejado: "32/40 km" ou "3:10/4:00".</summary>
    public static string Parcial(Modalidade modalidade, int feito, int planejado, UnidadeDistancia unidade) =>
        ModalidadeInfo.Volume(modalidade) == TipoVolume.Tempo
            ? $"{Horas(feito)}/{Horas(planejado)}"
            : UnitFormatter.FormatarDistanciaParcial(feito, planejado, unidade);
}
