using CnEndurance.Web.Data;
using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Account;

/// <summary>
/// Foto de perfil no bucket privado (IFileStorage). Chave: <c>users/{userId:N}/perfil/{guid}.jpg</c>, registrada
/// em <c>ApplicationUser.FotoPerfilKey</c> — a exclusão de conta (Privacy) apaga a chave e o prefixo <c>users/{id:N}/</c>.
/// A imagem é decodificada e regravada em JPEG (orientação EXIF aplicada, lado máximo <see cref="LadoMaximo"/>),
/// o que descarta EXIF/GPS e qualquer outro metadado.
/// A foto de perfil é exibida para qualquer usuário logado (avatar na busca, listas e convite);
/// a URL pré-assinada é de curta duração.
/// </summary>
public sealed class FotoPerfilService(AppDbContext db, IFileStorage storage, ILogger<FotoPerfilService> logger)
{
    public const long TamanhoMaximo = 5 * 1024 * 1024;
    public const int LadoMaximo = 512;
    private const long MaxPixels = 50_000_000; // evita "bomba de descompressão"
    private const int QualidadeJpeg = 85;

    public static string Prefixo(Guid userId) => $"users/{userId:N}/perfil/";

    public enum Resultado { Ok, Vazia, GrandeDemais, FormatoInvalido }

    public async Task<Resultado> EnviarAsync(Guid userId, IFormFile? arquivo, CancellationToken ct = default)
    {
        if (arquivo is null || arquivo.Length == 0) return Resultado.Vazia;
        if (arquivo.Length > TamanhoMaximo) return Resultado.GrandeDemais;

        byte[] dados;
        await using (var ms = new MemoryStream())
        {
            await arquivo.CopyToAsync(ms, ct);
            dados = ms.ToArray();
        }
        if (DetectarFormato(dados.AsSpan(0, Math.Min(dados.Length, 16))) is null) return Resultado.FormatoInvalido;
        var jpeg = Processar(dados);
        if (jpeg is null) return Resultado.FormatoInvalido;

        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
        var antiga = user.FotoPerfilKey;
        var key = $"{Prefixo(userId)}{Guid.NewGuid():N}.jpg";
        await using (var stream = new MemoryStream(jpeg))
            await storage.UploadAsync(key, stream, "image/jpeg", ct);
        user.FotoPerfilKey = key;
        await db.SaveChangesAsync(ct);

        if (antiga is not null) await ApagarSilenciosoAsync(antiga, ct);
        return Resultado.Ok;
    }

    public async Task RemoverAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
        if (user.FotoPerfilKey is null) return;
        var antiga = user.FotoPerfilKey;
        user.FotoPerfilKey = null;
        await db.SaveChangesAsync(ct);
        await ApagarSilenciosoAsync(antiga, ct);
    }

    /// <summary>URL pré-assinada da foto (null se não houver).</summary>
    public async Task<string?> UrlAsync(string? key, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(key)) return null;
        try
        {
            return await storage.GetPresignedUrlAsync(key, ct: ct);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Não foi possível gerar URL da foto {Key}", key);
            return null;
        }
    }

    /// <summary>URLs para várias chaves (listas). Chaves nulas são ignoradas.</summary>
    public async Task<IReadOnlyDictionary<string, string>> UrlsAsync(IEnumerable<string?> keys, CancellationToken ct = default)
    {
        var dict = new Dictionary<string, string>();
        foreach (var k in keys.OfType<string>().Distinct())
            if (await UrlAsync(k, ct) is { } url) dict[k] = url;
        return dict;
    }

    /// <summary>Reconhece JPEG, PNG e WebP pelos bytes iniciais (não confia no Content-Type do navegador).</summary>
    public static (string Ext, string ContentType)? DetectarFormato(ReadOnlySpan<byte> h) => PhotoProcessor.DetectarFormato(h) switch
    {
        PhotoFormat.Jpeg => ("jpg", "image/jpeg"),
        PhotoFormat.Png => ("png", "image/png"),
        PhotoFormat.WebP => ("webp", "image/webp"),
        _ => null, // HEIC: o navegador converte antes; cru não é aceito na foto de perfil
    };

    /// <summary>
    /// Decodifica, aplica a orientação EXIF, reduz para no máximo <see cref="LadoMaximo"/> px e regrava em JPEG
    /// sem metadados (EXIF/GPS descartados) — mesmo processamento das fotos de treino (<see cref="PhotoProcessor"/>).
    /// Nulo se a imagem não puder ser lida.
    /// </summary>
    public static byte[]? Processar(byte[] dados) => PhotoProcessor.Reencodar(dados, LadoMaximo, QualidadeJpeg, MaxPixels)?.Jpeg;

    private async Task ApagarSilenciosoAsync(string key, CancellationToken ct)
    {
        try { await storage.DeleteAsync(key, ct); }
        catch (Exception e) { logger.LogWarning(e, "Falha ao apagar foto antiga {Key}", key); }
    }
}
