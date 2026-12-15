using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Infrastructure.Storage;

/// <summary>Implementação S3/MinIO de <see cref="IFileStorage"/> (AWSSDK.S3, path-style).</summary>
public sealed class S3FileStorage(IAmazonS3 s3, IOptions<StorageOptions> options) : IFileStorage
{
    private readonly StorageOptions _opt = options.Value;
    private readonly Lazy<AmazonS3Client> _presigner = new(() => CreateClient(options.Value, options.Value.PublicUrl ?? options.Value.ServiceUrl));

    public static AmazonS3Client CreateClient(StorageOptions opt, string? serviceUrl = null)
    {
        var config = new AmazonS3Config
        {
            ServiceURL = serviceUrl ?? opt.ServiceUrl,
            ForcePathStyle = opt.ForcePathStyle,
            AuthenticationRegion = opt.Region,
            UseHttp = (serviceUrl ?? opt.ServiceUrl).StartsWith("http://", StringComparison.OrdinalIgnoreCase),
            // MinIO e outros compatíveis: só calcular/validar checksum quando a operação exigir.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };
        return new AmazonS3Client(new BasicAWSCredentials(opt.AccessKey, opt.SecretKey), config);
    }

    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct = default)
    {
        var request = new PutObjectRequest
        {
            BucketName = _opt.Bucket,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false,
            UseChunkEncoding = false,
        };
        await s3.PutObjectAsync(request, ct);
    }

    public async Task<Stream> OpenReadAsync(string key, CancellationToken ct = default)
    {
        using var response = await s3.GetObjectAsync(_opt.Bucket, key, ct);
        var ms = new MemoryStream();
        await response.ResponseStream.CopyToAsync(ms, ct);
        ms.Position = 0;
        return ms;
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken ct = default)
    {
        try
        {
            await s3.GetObjectMetadataAsync(_opt.Bucket, key, ct);
            return true;
        }
        catch (AmazonS3Exception e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public Task DeleteAsync(string key, CancellationToken ct = default) =>
        s3.DeleteObjectAsync(_opt.Bucket, key, ct);

    public async Task DeletePrefixAsync(string prefix, CancellationToken ct = default)
    {
        var request = new ListObjectsV2Request { BucketName = _opt.Bucket, Prefix = prefix };
        ListObjectsV2Response response;
        do
        {
            response = await s3.ListObjectsV2Async(request, ct);
            if (response.S3Objects is { Count: > 0 })
            {
                await s3.DeleteObjectsAsync(new DeleteObjectsRequest
                {
                    BucketName = _opt.Bucket,
                    Objects = response.S3Objects.Select(o => new KeyVersion { Key = o.Key }).ToList(),
                }, ct);
            }
            request.ContinuationToken = response.NextContinuationToken;
        } while (response.IsTruncated == true);
    }

    public Task<string> GetPresignedUrlAsync(string key, TimeSpan? validade = null, CancellationToken ct = default)
    {
        var publicUrl = _opt.PublicUrl ?? _opt.ServiceUrl;
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _opt.Bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(validade ?? TimeSpan.FromMinutes(_opt.PresignedUrlMinutes)),
            Protocol = publicUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? Protocol.HTTPS : Protocol.HTTP,
        };
        return _presigner.Value.GetPreSignedURLAsync(request);
    }
}
