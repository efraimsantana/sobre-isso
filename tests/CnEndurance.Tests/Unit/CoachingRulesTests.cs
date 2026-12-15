using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Coaching;

namespace CnEndurance.Tests.Unit;

/// <summary>Regras puras do vínculo, grupos, convite e foto de perfil (Fase 1).</summary>
public class CoachingRulesTests
{
    [Theory]
    [InlineData(CoachingStatus.Pending, AcaoVinculo.Aceitar, LadoVinculo.Treinador, true)]
    [InlineData(CoachingStatus.Pending, AcaoVinculo.Recusar, LadoVinculo.Treinador, true)]
    [InlineData(CoachingStatus.Pending, AcaoVinculo.Cancelar, LadoVinculo.Atleta, true)]
    [InlineData(CoachingStatus.Active, AcaoVinculo.Encerrar, LadoVinculo.Atleta, true)]
    [InlineData(CoachingStatus.Active, AcaoVinculo.Encerrar, LadoVinculo.Treinador, true)]
    // atleta não aceita/recusa a própria solicitação; treinador não "cancela"
    [InlineData(CoachingStatus.Pending, AcaoVinculo.Aceitar, LadoVinculo.Atleta, false)]
    [InlineData(CoachingStatus.Pending, AcaoVinculo.Recusar, LadoVinculo.Atleta, false)]
    [InlineData(CoachingStatus.Pending, AcaoVinculo.Cancelar, LadoVinculo.Treinador, false)]
    // pendente não se encerra (cancela/recusa); ativo não se aceita de novo
    [InlineData(CoachingStatus.Pending, AcaoVinculo.Encerrar, LadoVinculo.Atleta, false)]
    [InlineData(CoachingStatus.Active, AcaoVinculo.Aceitar, LadoVinculo.Treinador, false)]
    [InlineData(CoachingStatus.Active, AcaoVinculo.Cancelar, LadoVinculo.Atleta, false)]
    // estados finais
    [InlineData(CoachingStatus.Rejected, AcaoVinculo.Aceitar, LadoVinculo.Treinador, false)]
    [InlineData(CoachingStatus.Cancelled, AcaoVinculo.Aceitar, LadoVinculo.Treinador, false)]
    [InlineData(CoachingStatus.Ended, AcaoVinculo.Encerrar, LadoVinculo.Treinador, false)]
    [InlineData(CoachingStatus.Ended, AcaoVinculo.Aceitar, LadoVinculo.Treinador, false)]
    public void Transicoes_DoVinculo(CoachingStatus atual, AcaoVinculo acao, LadoVinculo lado, bool permitido) =>
        Assert.Equal(permitido, VinculoRegras.PodeAplicar(atual, acao, lado));

    [Fact]
    public void Aplicar_CarimbaDatas_E_LancaEmTransicaoInvalida()
    {
        var agora = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
        var rel = new CoachingRelationship { Status = CoachingStatus.Pending };

        VinculoRegras.Aplicar(rel, AcaoVinculo.Aceitar, LadoVinculo.Treinador, agora);
        Assert.Equal(CoachingStatus.Active, rel.Status);
        Assert.Equal(agora, rel.RespondidoEm);
        Assert.Null(rel.EncerradoEm);

        VinculoRegras.Aplicar(rel, AcaoVinculo.Encerrar, LadoVinculo.Atleta, agora.AddDays(30));
        Assert.Equal(CoachingStatus.Ended, rel.Status);
        Assert.Equal(agora.AddDays(30), rel.EncerradoEm);

        Assert.Throws<InvalidOperationException>(() => VinculoRegras.Aplicar(rel, AcaoVinculo.Aceitar, LadoVinculo.Treinador, agora));
    }

    [Theory]
    [InlineData(CoachingStatus.Pending, true)]
    [InlineData(CoachingStatus.Active, true)]
    [InlineData(CoachingStatus.Rejected, false)]
    [InlineData(CoachingStatus.Cancelled, false)]
    [InlineData(CoachingStatus.Ended, false)]
    public void EstaAberto_SoPendingEActive(CoachingStatus s, bool aberto) => Assert.Equal(aberto, VinculoRegras.EstaAberto(s));

    [Fact]
    public void Normalizar_TiraEspacos_LimitaTamanho_E_VazioViraNull()
    {
        Assert.Null(VinculoRegras.Normalizar("   ", 10));
        Assert.Null(VinculoRegras.Normalizar(null, 10));
        Assert.Equal("Maratona", VinculoRegras.Normalizar("  Maratona ", 100));
        Assert.Equal("abc", VinculoRegras.Normalizar("abcdef", 3));
    }

    [Theory]
    [InlineData("#fd5602", "#FD5602")]
    [InlineData("#3B82F6", "#3B82F6")]
    [InlineData("red", null)]
    [InlineData("#FFF", null)]
    [InlineData("#12345G", null)]
    [InlineData("#123456;background:url(x)", null)]
    [InlineData(null, null)]
    public void CorDoGrupo_SoHexRRGGBB(string? entrada, string? esperado) => Assert.Equal(esperado, GrupoService.CorValida(entrada));

    [Fact]
    public void EscaparLike_NeutralizaCuringas() =>
        Assert.Equal("100\\%\\_a\\\\b", CoachingQueries.EscaparLike("100%_a\\b"));

    [Fact]
    public void QrCode_GeraSvg()
    {
        var svg = ConviteService.QrSvg("https://app.cnendurance.com.br/convite/ABCD2345");
        Assert.StartsWith("<svg", svg.TrimStart());
        Assert.Contains("viewBox", svg);
    }

    [Fact]
    public void FotoPerfil_ReconheceFormatoPelosBytes()
    {
        Assert.Equal("jpg", FotoPerfilService.DetectarFormato([0xFF, 0xD8, 0xFF, 0xE0])?.Ext);
        Assert.Equal("png", FotoPerfilService.DetectarFormato([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0])?.Ext);
        Assert.Equal("webp", FotoPerfilService.DetectarFormato("RIFF\0\0\0\0WEBPVP8 "u8)?.Ext);
        Assert.Null(FotoPerfilService.DetectarFormato("<svg onload=alert(1)>"u8));
        Assert.Null(FotoPerfilService.DetectarFormato([]));
    }

    [Fact]
    public void Avatar_Iniciais()
    {
        Assert.Equal("AC", new AvatarModel("Ana Corredora", null).Iniciais);
        Assert.Equal("J", new AvatarModel("joão", null).Iniciais);
        Assert.Equal("?", new AvatarModel("  ", null).Iniciais);
    }
}
