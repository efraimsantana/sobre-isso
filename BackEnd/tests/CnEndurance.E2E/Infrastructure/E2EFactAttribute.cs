namespace CnEndurance.E2E.Infrastructure;

/// <summary>
/// Teste E2E (navegador real): só roda com <c>CN_E2E=1</c>, para o <c>dotnet test</c> padrão não depender de
/// navegador instalado. Ver BackEnd/tests/CnEndurance.E2E/README.md.
/// </summary>
public sealed class E2EFactAttribute : FactAttribute
{
    public E2EFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("CN_E2E") != "1")
            Skip = "E2E desligado: defina CN_E2E=1 (precisa do Docker e do Chromium do Playwright).";
    }
}
