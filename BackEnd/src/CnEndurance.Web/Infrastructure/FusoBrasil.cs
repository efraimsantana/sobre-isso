namespace CnEndurance.Web.Infrastructure;

/// <summary>
/// Dia e hora no fuso dos usuários (Brasília). O servidor de produção roda em UTC: <c>DateTime.Now</c>,
/// <c>DateTime.Today</c> e <c>ToLocalTime()</c> viram o dia às 21h de Brasília, então não os use.
/// </summary>
public static class FusoBrasil
{
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static DateOnly Hoje(TimeProvider? clock = null) =>
        DateOnly.FromDateTime((clock ?? TimeProvider.System).GetUtcNow().UtcDateTime.EmBrasilia());

    /// <summary>Converte um instante UTC (como vem do banco) para a hora de Brasília.</summary>
    public static DateTime EmBrasilia(this DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Fuso);
}
