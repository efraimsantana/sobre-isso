namespace CnEndurance.Web.Infrastructure.Storage;

public class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>Endpoint S3 usado pela aplicação (ex.: http://localhost:9000 ou http://minio:9000 no compose).</summary>
    public string ServiceUrl { get; set; } = "http://localhost:9000";
    /// <summary>Endpoint usado nas URLs pré-assinadas entregues ao navegador. Nulo = ServiceUrl.</summary>
    public string? PublicUrl { get; set; }
    public string Bucket { get; set; } = "workout-photos";
    public string AccessKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
    public string Region { get; set; } = "us-east-1";
    /// <summary>Obrigatório para MinIO.</summary>
    public bool ForcePathStyle { get; set; } = true;
    public int PresignedUrlMinutes { get; set; } = 15;
}
