using Microsoft.Playwright;

namespace CnEndurance.E2E.Infrastructure;

/// <summary>
/// Motor do navegador dos E2E, escolhido por <c>CN_E2E_BROWSER</c>: <c>chromium</c> (padrão) ou <c>webkit</c>
/// (o motor do Safari, no build do Playwright; aproxima o Safari do iPhone, mas não é o Safari do iOS).
/// No WebKit todo celular vira iPhone, para o teste se parecer com quem usa Safari.
/// </summary>
public static class Navegador
{
    public static string Motor { get; } =
        (Environment.GetEnvironmentVariable("CN_E2E_BROWSER") is { Length: > 0 } m ? m : "chromium").Trim().ToLowerInvariant();

    public static bool EhWebKit => Motor == "webkit";

    /// <summary>Chromium do Playwright (se a revisão não estiver instalada, tenta Edge e Chrome do sistema) ou WebKit.</summary>
    public static async Task<IBrowser> AbrirAsync(IPlaywright playwright)
    {
        var headless = Environment.GetEnvironmentVariable("CN_E2E_HEADED") != "1";
        if (EhWebKit)
            return await playwright.Webkit.LaunchAsync(new() { Headless = headless });
        if (Motor != "chromium")
            throw new InvalidOperationException($"CN_E2E_BROWSER='{Motor}' não suportado: use chromium ou webkit.");

        var canal = Environment.GetEnvironmentVariable("CN_E2E_CHANNEL");
        var tentativas = canal is { Length: > 0 } ? [canal] : new[] { "", "msedge", "chrome" };
        PlaywrightException? ultimo = null;
        foreach (var c in tentativas)
        {
            try
            {
                return await playwright.Chromium.LaunchAsync(new() { Headless = headless, Channel = c == "" ? null : c });
            }
            catch (PlaywrightException e) { ultimo = e; }
        }
        throw ultimo!;
    }

    /// <summary>Contexto de celular; no WebKit, aparelhos Android viram "iPhone 13".</summary>
    public static BrowserNewContextOptions Celular(IPlaywright playwright, string baseUrl, string aparelho = "Pixel 7") =>
        new(playwright.Devices[EhWebKit && !aparelho.StartsWith("iPhone") ? "iPhone 13" : aparelho])
        {
            BaseURL = baseUrl, Locale = "pt-BR",
        };
}
