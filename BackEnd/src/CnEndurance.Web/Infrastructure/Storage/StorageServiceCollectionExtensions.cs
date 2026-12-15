using Amazon.S3;
using Microsoft.Extensions.Options;

namespace CnEndurance.Web.Infrastructure.Storage;

public static class StorageServiceCollectionExtensions
{
    public static IServiceCollection AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.Section));
        services.AddSingleton<IAmazonS3>(sp => S3FileStorage.CreateClient(sp.GetRequiredService<IOptions<StorageOptions>>().Value));
        services.AddSingleton<IFileStorage, S3FileStorage>();
        return services;
    }
}
