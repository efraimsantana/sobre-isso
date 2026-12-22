using System.Text.RegularExpressions;
using CnEndurance.Web.Domain;

namespace CnEndurance.Web.Features.Zones;

/// <summary>Referências de zonas informadas pelo atleta ou treinador. Pace (corrida) sempre em s/km; FTP (ciclismo) em watts.</summary>
public sealed record ZonasInput(
    int? PaceLimiarSegKm,
    int? FcLimiar,
    int? FcMax,
    int? FcRepouso,
    MetodoFc MetodoFc,
    ModeloZonas? Sobrescrita,
    int? FtpWatts = null);

/// <summary>Validação pura das referências e de modelos de zonas (sem banco).</summary>
public static partial class ZonasValidator
{
    public const int PaceMinSegKm = 120;  // 2:00/km
    public const int PaceMaxSegKm = 900;  // 15:00/km
    public const int FcMinima = 30;
    public const int FcMaxima = 250;

    public static IReadOnlyList<string> Validar(ZonasInput input, Modalidade modalidade = Modalidade.Corrida)
    {
        var erros = new List<string>();
        if (modalidade == Modalidade.Ciclismo)
        {
            if (input.PaceLimiarSegKm is not null) erros.Add("Pace de limiar não se aplica ao ciclismo: use o FTP.");
            if (input.FtpWatts is int ftp && (ftp < ModalidadeInfo.FtpMin || ftp > ModalidadeInfo.FtpMax))
                erros.Add($"O FTP deve ficar entre {ModalidadeInfo.FtpMin} e {ModalidadeInfo.FtpMax} W.");
        }
        else if (input.FtpWatts is not null) erros.Add("FTP só se aplica ao ciclismo.");
        else if (input.PaceLimiarSegKm is int p && (p < PaceMinSegKm || p > PaceMaxSegKm))
            erros.Add("Pace de limiar fora do esperado (entre 2:00 e 15:00 por km).");

        void Fc(int? v, string nome)
        {
            if (v is int x && (x < FcMinima || x > FcMaxima)) erros.Add($"{nome} deve ficar entre {FcMinima} e {FcMaxima} bpm.");
        }
        Fc(input.FcLimiar, "FC de limiar");
        Fc(input.FcMax, "FC máxima");
        Fc(input.FcRepouso, "FC de repouso");

        if (input.FcRepouso is int rep && input.FcMax is int max && rep >= max)
            erros.Add("A FC de repouso precisa ser menor que a FC máxima.");
        if (input.FcLimiar is int lim && input.FcMax is int max2 && lim > max2)
            erros.Add("A FC de limiar não pode passar da FC máxima.");
        if (input.MetodoFc == MetodoFc.Karvonen && (input.FcMax is null) != (input.FcRepouso is null))
            erros.Add("Para o método Karvonen informe a FC máxima e a FC de repouso.");

        if (input.Sobrescrita is not null) erros.AddRange(ValidarModelo(input.Sobrescrita));
        return erros;
    }

    /// <summary>Valida um modelo de zonas (padrão do treinador ou sobrescrita do atleta).</summary>
    public static IReadOnlyList<string> ValidarModelo(ModeloZonas modelo)
    {
        var erros = new List<string>();
        if (modelo.Zonas.Count is < 1 or > 9) { erros.Add("O modelo precisa ter de 1 a 9 zonas."); return erros; }

        var codigos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var z in modelo.Zonas)
        {
            var rotulo = string.IsNullOrWhiteSpace(z.Codigo) ? "Zona" : z.Codigo;
            if (!CodigoZonaRegex().IsMatch(z.Codigo ?? "")) erros.Add($"{rotulo}: código inválido (use Z1, Z2…).");
            else if (!codigos.Add(z.Codigo!)) erros.Add($"{rotulo}: código repetido.");
            if (string.IsNullOrWhiteSpace(z.Nome)) erros.Add($"{rotulo}: informe o nome.");

            Faixa(z.PacePctMin, z.PacePctMax, "pace (% do limiar)", 50, 250);
            Faixa(z.PotenciaPctMin, z.PotenciaPctMax, "potência (% do FTP)", 10, 300);
            Faixa(z.FcPctMin, z.FcPctMax, "FC (% do limiar)", 30, 130);
            Faixa(z.FcMaxPctMin, z.FcMaxPctMax, "FC (% da máxima/reserva)", 30, 110);

            void Faixa(decimal? min, decimal? max, string nome, decimal piso, decimal teto)
            {
                if (min is decimal a && (a < piso || a > teto) || max is decimal b && (b < piso || b > teto))
                    erros.Add($"{rotulo}: {nome} deve ficar entre {piso}% e {teto}%.");
                else if (min is decimal x && max is decimal y && x > y)
                    erros.Add($"{rotulo}: em {nome} o mínimo não pode passar do máximo.");
            }
        }
        return erros;
    }

    [GeneratedRegex("^Z[1-9]$", RegexOptions.IgnoreCase)]
    private static partial Regex CodigoZonaRegex();
}
