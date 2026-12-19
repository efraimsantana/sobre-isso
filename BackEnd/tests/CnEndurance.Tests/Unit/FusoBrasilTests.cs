using CnEndurance.Web.Infrastructure;

namespace CnEndurance.Tests.Unit;

public class FusoBrasilTests
{
    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }

    [Theory]
    [InlineData("2026-12-19T00:56:00Z", "2026-12-18")] // 21:56 em Brasília: ainda é dia 18
    [InlineData("2026-12-19T02:59:59Z", "2026-12-18")]
    [InlineData("2026-12-19T03:00:00Z", "2026-12-19")]
    public void Hoje_ViraAMeiaNoiteDeBrasilia(string agoraUtc, string esperado) =>
        Assert.Equal(DateOnly.Parse(esperado), FusoBrasil.Hoje(new RelogioFixo(DateTimeOffset.Parse(agoraUtc))));

    [Fact]
    public void EmBrasilia_ConverteInstanteUtc() =>
        Assert.Equal(new DateTime(2026, 12, 18, 21, 56, 0), new DateTime(2026, 12, 19, 0, 56, 0, DateTimeKind.Utc).EmBrasilia());
}
