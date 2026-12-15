using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CnEndurance.Web.Infrastructure;

/// <summary>Resposta JSON do /health: { "status": "Healthy", "checks": { "postgres": "Healthy", ... } }.</summary>
public static class HealthResponse
{
    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        var body = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString()),
        };
        return context.Response.WriteAsync(JsonSerializer.Serialize(body));
    }
}
