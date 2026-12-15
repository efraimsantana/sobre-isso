namespace CnEndurance.Web.Infrastructure.Storage;

/// <summary>
/// Armazenamento de arquivos (fotos) em um bucket S3 privado (MinIO em dev). Só fale S3 por aqui:
/// trocar de provedor (R2, AWS S3, Garage…) deve ser só configuração.
/// ATENÇÃO: gere URL pré-assinada SOMENTE depois de checar a permissão do usuário (ICoachingAccess).
/// </summary>
public interface IFileStorage
{
    Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string key, CancellationToken ct = default);
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);
    Task DeleteAsync(string key, CancellationToken ct = default);
    /// <summary>Apaga todos os objetos com o prefixo (ex.: exclusão de conta).</summary>
    Task DeletePrefixAsync(string prefix, CancellationToken ct = default);
    /// <summary>URL GET pré-assinada de curta duração (padrão: Storage:PresignedUrlMinutes).</summary>
    Task<string> GetPresignedUrlAsync(string key, TimeSpan? validade = null, CancellationToken ct = default);
}
