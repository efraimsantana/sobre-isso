using Amazon.S3;
using Amazon.S3.Model;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.Minio;
using Testcontainers.PostgreSql;

namespace CnEndurance.Tests.Infrastructure;

/// <summary>
/// Fixture compartilhada dos testes de integração: sobe PostgreSQL e MinIO reais (Testcontainers),
/// aplica as migrations e hospeda a aplicação com WebApplicationFactory. E-mails são capturados em
/// <see cref="Emails"/> (não há SMTP nos testes).
///
/// Uso: marque a classe de teste com [Collection(AppCollection.Name)] e receba AppFixture no construtor.
/// Os containers são criados uma vez por execução; use e-mails/ids únicos por teste (ex.: TestData.Email()).
/// </summary>
public sealed class AppFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    // minio/minio saiu do Docker Hub; usamos o fork comunitário (mesma imagem do docker-compose.yml).
    public const string MinioImage = "pgsty/minio:RELEASE.2026-08-04T00-00-00Z";
    public const string PostgresImage = "postgres:17.12";
    public const string Bucket = "workout-photos";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage)
        .WithDatabase("cnendurance")
        .WithUsername("cnendurance")
        .WithPassword("test_password")
        .Build();

    private readonly MinioContainer _minio = new MinioBuilder(MinioImage)
        .WithUsername("minioadmin")
        .WithPassword("minioadmin")
        .Build();

    public FakeEmailSender Emails { get; } = new();

    public string PostgresConnectionString => _postgres.GetConnectionString();
    public string MinioUrl => _minio.GetConnectionString();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _minio.StartAsync());

        using var s3 = S3FileStorage.CreateClient(StorageOptions());
        await s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket });

        // Força o host a subir (aplica migrations via Database:MigrateOnStartup).
        _ = Server;
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _minio.DisposeAsync().AsTask());
    }

    /// <summary>E-mails da configuração Admin:Emails nos testes. Cada um é usado por um único teste.</summary>
    public const string AdminConfigEmail = "admin-config@teste.local";
    public const string AdminConfigNaoConfirmadoEmail = "admin-config-nao-confirmado@teste.local";
    /// <summary>Usado por AdminLoginTests (papel concedido no login).</summary>
    public const string AdminConfigLoginEmail = "admin-config-login@teste.local";
    /// <summary>Usado por AdminLoginTests (papel concedido ao confirmar o e-mail).</summary>
    public const string AdminConfigConfirmacaoEmail = "admin-config-confirmacao@teste.local";

    public StorageOptions StorageOptions() => new()
    {
        ServiceUrl = MinioUrl,
        Bucket = Bucket,
        AccessKey = "minioadmin",
        SecretKey = "minioadmin",
        ForcePathStyle = true,
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", PostgresConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("UseHttpsRedirection", "false");
        builder.UseSetting("Storage:ServiceUrl", MinioUrl);
        builder.UseSetting("Storage:Bucket", Bucket);
        builder.UseSetting("Storage:AccessKey", "minioadmin");
        builder.UseSetting("Storage:SecretKey", "minioadmin");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        // Fortalecimento e Ciclismo ligados nos testes (em produção a flag começa desligada: só Corrida).
        builder.UseSetting("Modalidades:Habilitadas:0", "Corrida");
        builder.UseSetting("Modalidades:Habilitadas:1", "Fortalecimento");
        builder.UseSetting("Modalidades:Habilitadas:2", "Ciclismo");
        builder.UseSetting("Admin:Emails:0", AdminConfigEmail);
        builder.UseSetting("Admin:Emails:1", AdminConfigNaoConfirmadoEmail);
        builder.UseSetting("Admin:Emails:2", AdminConfigLoginEmail);
        builder.UseSetting("Admin:Emails:3", AdminConfigConfirmacaoEmail);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender<ApplicationUser>>();
            services.RemoveAll<CnEndurance.Web.Infrastructure.Email.IEmailSender>();
            services.AddSingleton<IEmailSender<ApplicationUser>>(Emails);
            services.AddSingleton<CnEndurance.Web.Infrastructure.Email.IEmailSender>(Emails);
        });
    }

    /// <summary>Executa código com um escopo de DI (DbContext, UserManager…).</summary>
    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider);
    }

    public Task WithScopeAsync(Func<IServiceProvider, Task> action) =>
        WithScopeAsync<object?>(async sp => { await action(sp); return null; });

    public Task WithDbAsync(Func<AppDbContext, Task> action) =>
        WithScopeAsync(sp => action(sp.GetRequiredService<AppDbContext>()));

    /// <summary>Cliente HTTP com cookies, sem seguir redirects (para inspecionar 302).</summary>
    public HttpClient CreateBrowser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true,
    });
}

[CollectionDefinition(Name)]
public sealed class AppCollection : ICollectionFixture<AppFixture>
{
    public const string Name = "app";
}
