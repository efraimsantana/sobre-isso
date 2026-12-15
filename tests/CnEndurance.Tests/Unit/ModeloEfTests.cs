using CnEndurance.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CnEndurance.Tests.Unit;

/// <summary>Modelo do EF sem avisos de configuração (montado sem conectar no banco).</summary>
public class ModeloEfTests
{
    [Fact]
    public void Modelo_SemAvisosDoEf()
    {
        var avisos = new List<string>();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=modelo_apenas")
            .UseSnakeCaseNamingConvention()
            .LogTo(m => avisos.Add(m), LogLevel.Warning)
            .Options;
        using var db = new AppDbContext(options);
        _ = db.Model; // força a montagem/validação do modelo
        Assert.DoesNotContain(avisos, a => a.Contains("GoalResultado"));
        Assert.Empty(avisos);
    }
}
