using CnEndurance.Web.Data;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;

namespace CnEndurance.Web.Features.Account;

/// <summary>
/// Foto de perfil no bucket privado (IFileStorage). Chave: <c>perfil/{userId}/{guid}.{ext}</c>
/// — a exclusão de conta (Privacy) pode apagar com <c>DeletePrefixAsync(FotoPerfilService.Prefixo(userId))</c>.
/// A foto de perfil é exibida para qualquer usuário logado (avatar na busca, listas e convite);
/// a URL pré-assinada é de curta duração.
/// </summary>
public sealed class FotoPerfilService(AppDbContext db, IFileStorage storage, ILogger<FotoPerfilService> logger)
{
    public const long TamanhoMaximo = 5 * 1024 * 1024;

    public static string Prefixo(Guid userId) => $"perfil/{userId}/";

    public enum Resultado { Ok, Vazia, GrandeDemais, FormatoInvalido }

    public async Task<Resultado> EnviarAsync(Guid userId, IFormFile? arquivo, CancellationToken ct = default)
    {
        if (arquivo is null || arquivo.Length == 0) return Resultado.Vazia;
        if (arquivo.Length > TamanhoMaximo) return Resultado.GrandeDemais;

        await using var stream = new MemoryStream();
        await arquivo.CopyToAsync(stream, ct);
        var formato = DetectarFormato(stream.GetBuffer().AsSpan(0, (int)Math.Min(stream.Length, 16)));
        if (formato is null) return Resultado.FormatoInvalido;
        stream.Position = 0;

        var user = await db.Users.SingleAsync(u => u.Id == userId, ct);
        var antiga = user.FotoPerfilKey;
        var key = $"{Prefixo(userId)}{Guid.NewGuid():N}.{formato.Value.Ext}";
        // TODO (Fase 4, junto com as fotos de treino): remover EXIF/GPS e gerar miniatura no servidor.
        await storage.UploadAsync(key, stream, formato.Value.ContentType, ct);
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
    public static (string Ext, string ContentType)? DetectarFormato(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return ("jpg", "image/jpeg");
        if (h.Length >= 8 && h[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ("png", "image/png");
        if (h.Length >= 12 && h[..4].SequenceEqual("RIFF"u8) && h[8..12].SequenceEqual("WEBP"u8)) return ("webp", "image/webp");
        return null;
    }

    private async Task ApagarSilenciosoAsync(string key, CancellationToken ct)
    {
        try { await storage.DeleteAsync(key, ct); }
        catch (Exception e) { logger.LogWarning(e, "Falha ao apagar foto antiga {Key}", key); }
    }
}
