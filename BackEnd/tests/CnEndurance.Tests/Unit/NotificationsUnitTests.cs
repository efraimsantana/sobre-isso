using CnEndurance.Web.Features.Notifications;

namespace CnEndurance.Tests.Unit;

public class NotificationsUnitTests
{
    private static readonly TimeZoneInfo Sp = TrainingReminderService.ResolverFuso("America/Sao_Paulo");

    [Fact]
    public void ProximaExecucao_AntesDaHora_EhHoje()
    {
        // 10:00 em São Paulo (UTC-3) = 13:00 UTC → próxima às 19:00 local = 22:00 UTC do mesmo dia.
        var agora = new DateTimeOffset(2026, 12, 15, 13, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 22, 0, 0, TimeSpan.Zero), TrainingReminderService.ProximaExecucao(agora, 19, Sp));
    }

    [Fact]
    public void ProximaExecucao_DepoisDaHora_EhAmanha()
    {
        var agora = new DateTimeOffset(2026, 12, 15, 23, 30, 0, TimeSpan.Zero); // 20:30 local
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 22, 0, 0, TimeSpan.Zero), TrainingReminderService.ProximaExecucao(agora, 19, Sp));
    }

    [Theory]
    [InlineData(30, "agora")]
    [InlineData(5 * 60, "há 5 min")]
    [InlineData(3 * 3600, "há 3 h")]
    public void TempoRelativo_Recente(int segundos, string esperado)
    {
        var agora = new DateTime(2026, 12, 15, 15, 0, 0, DateTimeKind.Utc);
        Assert.Equal(esperado, TempoRelativo.Formatar(agora.AddSeconds(-segundos), agora, Sp));
    }

    [Fact]
    public void TempoRelativo_Antigo()
    {
        var agora = new DateTime(2026, 12, 15, 15, 0, 0, DateTimeKind.Utc);
        Assert.Equal("ontem", TempoRelativo.Formatar(agora.AddHours(-26), agora, Sp));
        Assert.Equal("10/12", TempoRelativo.Formatar(agora.AddDays(-5), agora, Sp));
        Assert.Equal("10/12/2025", TempoRelativo.Formatar(agora.AddDays(-370), agora, Sp));
    }

    [Fact]
    public void Tipos_TemIcone()
    {
        Assert.All(NotificationTypes.Todos, t => Assert.NotEqual("bi-bell", NotificationTypes.Icone(t)));
    }
}

public class NotificationsPushEndpointTests
{
    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", true)]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc", true)]
    [InlineData("https://web.push.apple.com/QGx", true)]
    [InlineData("https://wns2-bn3p.notify.windows.com/w/?token=x", true)]
    [InlineData("https://FCM.googleapis.com/fcm/send/abc", true)]
    [InlineData("http://fcm.googleapis.com/fcm/send/abc", false)]
    [InlineData("https://fcm.googleapis.com:444/fcm/send/abc", false)]
    [InlineData("https://fcm.googleapis.com.evil.test/x", false)]
    [InlineData("https://evilfcm.googleapis.com/x", false)]
    [InlineData("https://sub.fcm.googleapis.com/x", true)]
    [InlineData("https://notgoogleapis.com/x", false)]
    [InlineData("https://user@fcm.googleapis.com/x", false)]
    [InlineData("https://localhost/x", false)]
    [InlineData("https://10.0.0.5/x", false)]
    [InlineData("nao-e-url", false)]
    [InlineData(null, false)]
    public void EndpointPermitido_SoServicosDePushConhecidos(string? endpoint, bool esperado) =>
        Assert.Equal(esperado, new CnEndurance.Web.Features.Notifications.NotificationsOptions().EndpointPermitido(endpoint));
}
