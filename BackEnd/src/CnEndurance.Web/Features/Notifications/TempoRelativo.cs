using System.Globalization;

namespace CnEndurance.Web.Features.Notifications;

/// <summary>"agora", "há 5 min", "há 3 h", "ontem", "12/12" — para a central de notificações.</summary>
public static class TempoRelativo
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    public static string Formatar(DateTime utc, DateTime agoraUtc, TimeZoneInfo? fuso = null)
    {
        var diff = agoraUtc - utc;
        if (diff < TimeSpan.FromMinutes(1)) return "agora";
        if (diff < TimeSpan.FromHours(1)) return $"há {(int)diff.TotalMinutes} min";
        if (diff < TimeSpan.FromHours(24)) return $"há {(int)diff.TotalHours} h";

        fuso ??= TrainingReminderService.ResolverFuso("America/Sao_Paulo");
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), fuso);
        var hoje = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(agoraUtc, DateTimeKind.Utc), fuso).Date;
        if (local.Date == hoje.AddDays(-1)) return "ontem";
        return local.Year == hoje.Year ? local.ToString("dd/MM", PtBr) : local.ToString("dd/MM/yyyy", PtBr);
    }
}
