using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace CnEndurance.Web.Infrastructure;

/// <summary>Nomes das políticas de rate limiting. Use <c>[EnableRateLimiting(RateLimitPolicies.Upload)]</c> no PageModel de upload.</summary>
public static class RateLimitPolicies
{
    /// <summary>Login, cadastro, recuperação de senha, exclusão de conta: por IP, só POST.</summary>
    public const string Auth = "auth";
    /// <summary>Upload de fotos: por usuário (ou IP), só POST.</summary>
    public const string Upload = "upload";

    /// <summary>Páginas protegidas pela política <see cref="Auth"/>.</summary>
    public static readonly string[] AuthPages =
    [
        "/Account/Login", "/Account/Register", "/Account/ForgotPassword", "/Account/ResendEmailConfirmation",
        "/Account/ResetPassword", "/Privacy/Index",
    ];
}

/// <summary>Configuração "RateLimiting" (limites por janela de 1 minuto).</summary>
public sealed class RateLimitingOptions
{
    public const string Section = "RateLimiting";
    public bool Habilitado { get; set; } = true;
    public int AuthPorMinuto { get; set; } = 10;
    public int UploadPorMinuto { get; set; } = 30;
}

/// <summary>Rate limiting (ASP.NET Core RateLimiter) e OpenTelemetry — infraestrutura de produção (Fase 6).</summary>
public static class ProductionExtensions
{
    public static IServiceCollection AddCnRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var opt = configuration.GetSection(RateLimitingOptions.Section).Get<RateLimitingOptions>() ?? new();
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (ctx, ct) =>
            {
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                    ctx.HttpContext.Response.Headers.RetryAfter = ((int)retry.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                ctx.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
                await ctx.HttpContext.Response.WriteAsync("Muitas tentativas em pouco tempo. Respira e tenta de novo em um minuto.", ct);
            };
            o.AddPolicy(RateLimitPolicies.Auth, ctx => Particao(ctx, opt, opt.AuthPorMinuto, porUsuario: false));
            o.AddPolicy(RateLimitPolicies.Upload, ctx => Particao(ctx, opt, opt.UploadPorMinuto, porUsuario: true));
        });
        return services;
    }

    /// <summary>Janela fixa de 1 min por IP (ou usuário). GET não é limitado; sem IP (testes/in-process) também não.</summary>
    internal static RateLimitPartition<string> Particao(HttpContext ctx, RateLimitingOptions opt, int limite, bool porUsuario)
    {
        var ip = ctx.Connection.RemoteIpAddress?.ToString();
        if (!opt.Habilitado || HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method) || ip is null)
            return RateLimitPartition.GetNoLimiter("livre");

        var chave = porUsuario && ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } uid ? "u:" + uid : "ip:" + ip;
        return RateLimitPartition.GetFixedWindowLimiter(chave, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, limite),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    }

    /// <summary>Aplica a política <see cref="RateLimitPolicies.Auth"/> às páginas de autenticação.</summary>
    public static void AddCnRateLimitConventions(this RazorPagesOptions o)
    {
        foreach (var page in RateLimitPolicies.AuthPages)
            o.Conventions.AddPageApplicationModelConvention(page, m => m.EndpointMetadata.Add(new EnableRateLimitingAttribute(RateLimitPolicies.Auth)));
    }

    /// <summary>
    /// OpenTelemetry (traces + métricas de ASP.NET Core, HttpClient, Npgsql e runtime) exportado via OTLP.
    /// Liga só se <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> estiver configurado (ex.: http://otel-collector:4317).
    /// </summary>
    public static IServiceCollection AddCnTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"])) return services;

        services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(configuration["OTEL_SERVICE_NAME"] ?? "cnendurance-web"))
            .WithTracing(t => t
                .AddAspNetCoreInstrumentation(a => a.Filter = ctx =>
                    !ctx.Request.Path.StartsWithSegments("/health") && !ctx.Request.Path.StartsWithSegments("/lib"))
                .AddHttpClientInstrumentation()
                .AddNpgsql()
                .AddOtlpExporter())
            .WithMetrics(m => m
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter("Npgsql")
                .AddOtlpExporter());
        return services;
    }
}
