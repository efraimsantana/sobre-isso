using SkiaSharp;

namespace CnEndurance.Web.Features.Feedback;

public enum PhotoFormat { Jpeg, Png, WebP, Heic }

public sealed record ProcessedPhoto(byte[] Jpeg, int Largura, int Altura, byte[] Miniatura);

/// <summary>
/// Processamento de fotos no servidor (SkiaSharp): identifica o formato pelos bytes (não confia no
/// Content-Type), corrige a orientação EXIF, reduz para no máx. 1600 px e regrava como JPEG — a regravação
/// descarta TODOS os metadados (EXIF, GPS, câmera). Gera também a miniatura (400 px).
///
/// HEIC/HEIF: os binários nativos do SkiaSharp para Windows/Linux não trazem decodificador HEIF. O navegador
/// já converte para JPEG antes do envio (feedback-photos.js; o Safari do iPhone decodifica HEIC); se um HEIC
/// chegar cru e o Skia não decodificar, a foto é rejeitada com mensagem amigável (<see cref="MensagemHeic"/>).
/// </summary>
public static class PhotoProcessor
{
    public const int MaxLado = 1600;
    public const int MiniaturaLado = 400;
    public const int QualidadeJpeg = 82;
    public const int QualidadeMiniatura = 75;
    /// <summary>Proteção contra "bomba" de descompressão.</summary>
    public const long MaxPixels = 60_000_000;

    public const string MensagemHeic =
        "Não conseguimos ler essa foto HEIC. Envie pelo app (ele converte para JPEG) ou, no iPhone, use Ajustes › Câmera › Formatos › \"Mais compatível\".";

    public static PhotoFormat? DetectarFormato(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return PhotoFormat.Jpeg;
        if (b.Length >= 8 && b[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return PhotoFormat.Png;
        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return PhotoFormat.WebP;
        if (b.Length >= 12 && b[4..8].SequenceEqual("ftyp"u8))
        {
            var brand = System.Text.Encoding.ASCII.GetString(b[8..12]);
            if (brand is "heic" or "heix" or "hevc" or "hevx" or "heim" or "heis" or "mif1" or "msf1") return PhotoFormat.Heic;
        }
        return null;
    }

    /// <summary>Decodifica, orienta, reduz e regrava sem metadados. Nulo se a imagem não puder ser lida.</summary>
    public static ProcessedPhoto? Processar(byte[] dados)
    {
        if (Reencodar(dados, MaxLado, QualidadeJpeg) is not { } principal) return null;
        using var reduzida = SKImage.FromEncodedData(principal.Jpeg);
        var (mini, _, _) = Renderizar(reduzida, SKEncodedOrigin.TopLeft, MiniaturaLado, QualidadeMiniatura);
        return new ProcessedPhoto(principal.Jpeg, principal.Largura, principal.Altura, mini);
    }

    /// <summary>
    /// Núcleo compartilhado (fotos de treino e foto de perfil): decodifica, aplica a orientação EXIF, reduz para no
    /// máximo <paramref name="maxLado"/> px e regrava em JPEG sem metadados. Nulo se a imagem não puder ser lida
    /// ou passar de <paramref name="maxPixels"/>.
    /// </summary>
    public static (byte[] Jpeg, int Largura, int Altura)? Reencodar(byte[] dados, int maxLado, int qualidade, long maxPixels = MaxPixels)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(dados));
        if (codec is null) return null;
        if ((long)codec.Info.Width * codec.Info.Height > maxPixels) return null;

        using var original = SKBitmap.Decode(codec);
        if (original is null) return null;
        using var imagem = SKImage.FromBitmap(original);
        return Renderizar(imagem, codec.EncodedOrigin, maxLado, qualidade);
    }

    private static (byte[] Jpeg, int W, int H) Renderizar(SKImage src, SKEncodedOrigin origem, int maxLado, int qualidade)
    {
        int sw = src.Width, sh = src.Height;
        var girada = origem is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (ow, oh) = girada ? (sh, sw) : (sw, sh);
        var escala = Math.Min(1.0, maxLado / (double)Math.Max(ow, oh));
        var tw = Math.Max(1, (int)Math.Round(ow * escala));
        var th = Math.Max(1, (int)Math.Round(oh * escala));

        using var surface = SKSurface.Create(new SKImageInfo(tw, th, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White); // PNG/WebP com transparência → fundo branco no JPEG
        canvas.Scale((float)tw / ow, (float)th / oh);
        canvas.Concat(MatrizOrientacao(origem, sw, sh));
        using var paint = new SKPaint();
        canvas.DrawImage(src, 0, 0, new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
        canvas.Flush();

        using var snapshot = surface.Snapshot();
        using var data = snapshot.Encode(SKEncodedImageFormat.Jpeg, qualidade);
        return (data.ToArray(), tw, th);
    }

    /// <summary>Matriz que leva o pixel (x, y) da imagem codificada para a posição exibida (EXIF Orientation 1–8).</summary>
    private static SKMatrix MatrizOrientacao(SKEncodedOrigin origem, int w, int h) => origem switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}
