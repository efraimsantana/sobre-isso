using CnEndurance.Web.Domain;
using CnEndurance.Web.Domain.Units;

namespace CnEndurance.Tests.Unit;

public class UnitFormatterTests
{
    [Theory]
    [InlineData(8000, UnidadeDistancia.Km, "8,0 km")]
    [InlineData(21097, UnidadeDistancia.Km, "21,1 km")]
    [InlineData(7250, UnidadeDistancia.Km, "7,25 km")]
    [InlineData(10500, UnidadeDistancia.Km, "10,5 km")]
    [InlineData(5030, UnidadeDistancia.Km, "5,03 km")]
    [InlineData(42195, UnidadeDistancia.Km, "42,2 km")]
    [InlineData(1609, UnidadeDistancia.Milha, "1,00 mi")]
    [InlineData(10000, UnidadeDistancia.Milha, "6,21 mi")]
    public void FormatarDistancia(int metros, UnidadeDistancia u, string esperado) =>
        Assert.Equal(esperado, UnitFormatter.FormatarDistancia(metros, u));

    [Theory]
    [InlineData(24000, 40000, UnidadeDistancia.Km, "24/40 km")]
    [InlineData(3500, 8000, UnidadeDistancia.Km, "3,5/8 km")]
    [InlineData(0, 21097, UnidadeDistancia.Km, "0/21,1 km")]
    [InlineData(8047, 16093, UnidadeDistancia.Milha, "5/10 mi")]
    public void FormatarDistanciaParcial(int feito, int total, UnidadeDistancia u, string esperado) =>
        Assert.Equal(esperado, UnitFormatter.FormatarDistanciaParcial(feito, total, u));

    [Theory]
    [InlineData(400, UnidadeDistancia.Km, "400 m")]
    [InlineData(800, UnidadeDistancia.Milha, "800 m")] // tiros ficam em metros nas duas unidades
    [InlineData(1000, UnidadeDistancia.Km, "1,0 km")]
    [InlineData(1609, UnidadeDistancia.Milha, "1,00 mi")]
    public void FormatarDistanciaPasso_TirosEmMetros(int metros, UnidadeDistancia u, string esperado) =>
        Assert.Equal(esperado, UnitFormatter.FormatarDistanciaPasso(metros, u));

    [Theory]
    [InlineData(240, UnidadeDistancia.Km, "4:00/km")]
    [InlineData(240, UnidadeDistancia.Milha, "6:26/mi")] // exemplo do plano
    [InlineData(275, UnidadeDistancia.Km, "4:35/km")]
    [InlineData(305, UnidadeDistancia.Km, "5:05/km")]
    public void FormatarPace(int segKm, UnidadeDistancia u, string esperado) =>
        Assert.Equal(esperado, UnitFormatter.FormatarPace(segKm, u));

    [Fact]
    public void FormatarFaixaPace_OrdenaDoMaisRapidoParaOMaisLento() =>
        Assert.Equal("4:35–4:50/km", UnitFormatter.FormatarFaixaPace(290, 275, UnidadeDistancia.Km));

    [Theory]
    [InlineData("4:00", UnidadeDistancia.Km, 240)]
    [InlineData("6:26", UnidadeDistancia.Milha, 240)]
    [InlineData("6:26/mi", UnidadeDistancia.Km, 240)] // sufixo explícito vence a preferência
    [InlineData(" 5:30/km ", UnidadeDistancia.Milha, 330)]
    [InlineData("430", UnidadeDistancia.Km, 270)] // teclado numérico do celular: sem ":"
    [InlineData("1005", UnidadeDistancia.Km, 605)]
    [InlineData("4.30", UnidadeDistancia.Km, 270)]
    [InlineData("4,30", UnidadeDistancia.Km, 270)]
    public void TryParsePace_Valido(string texto, UnidadeDistancia u, int esperado)
    {
        Assert.True(UnitFormatter.TryParsePace(texto, u, out var segKm));
        Assert.Equal(esperado, segKm);
    }

    [Theory]
    [InlineData("")]
    [InlineData("4")]
    [InlineData("4:60")]
    [InlineData("4:5")]
    [InlineData("4,5")]
    [InlineData("43")]
    [InlineData("12345")]
    [InlineData("abc")]
    [InlineData("0:00")]
    public void TryParsePace_Invalido(string texto) =>
        Assert.False(UnitFormatter.TryParsePace(texto, UnidadeDistancia.Km, out _));

    [Theory]
    [InlineData(240, UnidadeDistancia.Milha)]
    [InlineData(300, UnidadeDistancia.Milha)]
    [InlineData(333, UnidadeDistancia.Km)]
    public void Pace_IdaEVoltaSemDeriva(int segKm, UnidadeDistancia u)
    {
        var texto = UnitFormatter.FormatarPace(segKm, u);
        Assert.True(UnitFormatter.TryParsePace(texto, u, out var volta));
        Assert.InRange(Math.Abs(volta - segKm), 0, 1);
    }

    [Theory]
    [InlineData("10", UnidadeDistancia.Km, 10000)]
    [InlineData("5,5", UnidadeDistancia.Km, 5500)]
    [InlineData("5.5", UnidadeDistancia.Km, 5500)]
    [InlineData("800 m", UnidadeDistancia.Milha, 800)]
    [InlineData("1", UnidadeDistancia.Milha, 1609)]
    [InlineData("0,5 mi", UnidadeDistancia.Km, 805)]
    [InlineData("21,0975km", UnidadeDistancia.Milha, 21098)]
    public void TryParseDistancia(string texto, UnidadeDistancia u, int metros)
    {
        Assert.True(UnitFormatter.TryParseDistancia(texto, u, out var m));
        Assert.Equal(metros, m);
    }

    [Theory]
    [InlineData(2700, "45:00")]
    [InlineData(3930, "1:05:30")]
    [InlineData(59, "0:59")]
    public void FormatarDuracao(int seg, string esperado) => Assert.Equal(esperado, UnitFormatter.FormatarDuracao(seg));

    [Theory]
    [InlineData("45", 2700)]
    [InlineData("45:00", 2700)]
    [InlineData("1:05:30", 3930)]
    public void TryParseDuracao(string texto, int esperado)
    {
        Assert.True(UnitFormatter.TryParseDuracao(texto, out var seg));
        Assert.Equal(esperado, seg);
    }

    [Theory]
    [InlineData("1:60")]
    [InlineData("x")]
    [InlineData("1:2:3:4")]
    public void TryParseDuracao_Invalido(string texto) => Assert.False(UnitFormatter.TryParseDuracao(texto, out _));

    [Fact]
    public void CalcularPace() => Assert.Equal(300, UnitFormatter.CalcularPaceSegKm(10000, 3000));

    [Theory]
    [InlineData(Modalidade.Corrida, 240, UnidadeDistancia.Km, "4:00/km")]
    [InlineData(Modalidade.Ciclismo, 120, UnidadeDistancia.Km, "30,0 km/h")]
    [InlineData(Modalidade.Ciclismo, 120, UnidadeDistancia.Milha, "18,6 mph")]
    [InlineData(Modalidade.Natacao, 1100, UnidadeDistancia.Km, "1:50/100 m")]
    public void FormatarRitmo_PorModalidade(Modalidade m, int segKm, UnidadeDistancia u, string esperado) =>
        Assert.Equal(esperado, UnitFormatter.FormatarRitmo(m, segKm, u));
}
