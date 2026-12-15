using Amazon.S3.Model;
using CnEndurance.Tests.Infrastructure;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.Minio;
using Testcontainers.PostgreSql;

namespace CnEndurance.E2E.Infrastructure;

/// <summary>
/// App real para o navegador: PostgreSQL e MinIO em containers (Testcontainers) e a aplicação no Kestrel
/// (WebApplicationFactory.UseKestrel, porta livre). E-mails capturados em <see cref="Emails"/>.
/// </summary>
public sealed class E2EApp : WebApplicationFactory<Program>
{
    private const string Bucket = "workout-photos";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17.12")
        .WithDatabase("cnendurance_e2e").WithUsername("cnendurance").WithPassword("test_password").Build();

    private readonly MinioContainer _minio = new MinioBuilder("pgsty/minio:RELEASE.2026-08-04T00-00-00Z")
        .WithUsername("minioadmin").WithPassword("minioadmin").Build();

    public FakeEmailSender Emails { get; } = new();

    /// <summary>URL base do Kestrel (ex.: http://127.0.0.1:54321).</summary>
    public string BaseUrl { get; private set; } = "";

    public static async Task<E2EApp> IniciarAsync()
    {
        var app = new E2EApp();
        await Task.WhenAll(app._postgres.StartAsync(), app._minio.StartAsync());
        using (var s3 = S3FileStorage.CreateClient(app.Storage()))
            await s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket });
        app.UseKestrel(0);
        app.StartServer();
        app.BaseUrl = app.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        return app;
    }

    private StorageOptions Storage() => new()
    {
        ServiceUrl = _minio.GetConnectionString(), Bucket = Bucket, AccessKey = "minioadmin", SecretKey = "minioadmin", ForcePathStyle = true,
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseStaticWebAssets(); // CSS/JS do wwwroot e das libs (fora de Development não é automático)
        builder.UseSetting("ConnectionStrings:Default", _postgres.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("UseHttpsRedirection", "false");
        builder.UseSetting("Storage:ServiceUrl", _minio.GetConnectionString());
        builder.UseSetting("Storage:Bucket", Bucket);
        builder.UseSetting("Storage:AccessKey", "minioadmin");
        builder.UseSetting("Storage:SecretKey", "minioadmin");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.UseSetting("RateLimiting:Habilitado", "false");
        builder.UseSetting("Notifications:Lembrete:Habilitado", "false");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender<ApplicationUser>>();
            services.RemoveAll<CnEndurance.Web.Infrastructure.Email.IEmailSender>();
            services.AddSingleton<IEmailSender<ApplicationUser>>(Emails);
            services.AddSingleton<CnEndurance.Web.Infrastructure.Email.IEmailSender>(Emails);
        });
    }

    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _minio.DisposeAsync().AsTask());
    }
}
