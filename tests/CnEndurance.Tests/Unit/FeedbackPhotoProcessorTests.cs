using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Features.Feedback;
using SkiaSharp;

namespace CnEndurance.Tests.Unit;

public class FeedbackPhotoProcessorTests
{
    [Fact]
    public void RemoveExifEGps_ERegravaComoJpeg()
    {
        var original = TestData.ComExif(TestData.Jpeg());
        Assert.True(TestData.ContemExif(original)); // sanidade: a entrada tem EXIF com GPS

        var r = PhotoProcessor.Processar(original);

        Assert.NotNull(r);
        Assert.Equal(PhotoFormat.Jpeg, PhotoProcessor.DetectarFormato(r.Jpeg));
        Assert.False(TestData.ContemExif(r.Jpeg));
        Assert.False(TestData.ContemExif(r.Miniatura));
    }

    [Fact]
    public void ReduzParaNoMaximo1600px_EGeraMiniatura()
    {
        var r = PhotoProcessor.Processar(TestData.Jpeg(3200, 2400))!;
        Assert.Equal((1600, 1200), (r.Largura, r.Altura));
        using var mini = SKBitmap.Decode(r.Miniatura);
        Assert.Equal(PhotoProcessor.MiniaturaLado, Math.Max(mini.Width, mini.Height));
    }

    [Fact]
    public void AplicaOrientacaoExif_AntesDeDescartarMetadados()
    {
        // Orientation 6 = girar 90° no sentido horário: 800×400 vira 400×800.
        var r = PhotoProcessor.Processar(TestData.ComExif(TestData.Jpeg(800, 400), orientacao: 6))!;
        Assert.Equal((400, 800), (r.Largura, r.Altura));
        // O canto preto (superior esquerdo do original) vai para o canto superior direito.
        using var bmp = SKBitmap.Decode(r.Jpeg);
        Assert.True(bmp.GetPixel(390, 10).Red < 60);
        Assert.True(bmp.GetPixel(10, 10).Red > 200);
    }

    [Fact]
    public void DetectaFormatoPelosBytes()
    {
        Assert.Equal(PhotoFormat.Jpeg, PhotoProcessor.DetectarFormato(TestData.Jpeg(10, 10)));
        Assert.Equal(PhotoFormat.Png, PhotoProcessor.DetectarFormato([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0]));
        Assert.Equal(PhotoFormat.WebP, PhotoProcessor.DetectarFormato("RIFF\0\0\0\0WEBPVP8 "u8));
        Assert.Equal(PhotoFormat.Heic, PhotoProcessor.DetectarFormato("\0\0\0\u0018ftypheic\0\0\0\0"u8));
        Assert.Null(PhotoProcessor.DetectarFormato("%PDF-1.7 qualquer coisa"u8));
        Assert.Null(PhotoProcessor.DetectarFormato("\0\0\0\u0018ftypavif\0\0\0\0"u8));
    }

    [Fact]
    public void ImagemCorrompida_RetornaNulo() =>
        Assert.Null(PhotoProcessor.Processar([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5]));

    [Fact]
    public void ValidacaoDoRegistro()
    {
        var ok = new ExecutionInput { DuracaoSeg = 3600, Rpe = 6, Sensacao = 4 };
        Assert.Empty(ExecutionService.Validar(ok, CnEndurance.Web.Domain.Modalidade.Corrida));

        var semTempo = new ExecutionInput { Rpe = 6, Sensacao = 4 };
        Assert.Contains(nameof(ExecutionInput.DuracaoSeg), ExecutionService.Validar(semTempo, CnEndurance.Web.Domain.Modalidade.Corrida).Keys);

        var rpeInvalido = new ExecutionInput { DuracaoSeg = 60, Rpe = 11, Sensacao = 0 };
        var erros = ExecutionService.Validar(rpeInvalido, CnEndurance.Web.Domain.Modalidade.Corrida);
        Assert.Contains(nameof(ExecutionInput.Rpe), erros.Keys);
        Assert.Contains(nameof(ExecutionInput.Sensacao), erros.Keys);

        var dorSemLocal = new ExecutionInput { DuracaoSeg = 60, Rpe = 5, Sensacao = 3, TeveDor = true };
        Assert.Contains(nameof(ExecutionInput.DorLocal), ExecutionService.Validar(dorSemLocal, CnEndurance.Web.Domain.Modalidade.Corrida).Keys);

        // "Não fiz" dispensa os demais campos.
        Assert.Empty(ExecutionService.Validar(new ExecutionInput { Resultado = ResultadoTreino.NaoFiz }, CnEndurance.Web.Domain.Modalidade.Corrida));
    }
}
