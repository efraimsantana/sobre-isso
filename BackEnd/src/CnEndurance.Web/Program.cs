using System.Globalization;
using CnEndurance.Web.Data;
using CnEndurance.Web.Domain;
using CnEndurance.Web.Features.Account;
using CnEndurance.Web.Features.Calendar;
using CnEndurance.Web.Features.Catalog;
using CnEndurance.Web.Features.Coaching;
using CnEndurance.Web.Features.Feedback;
using CnEndurance.Web.Features.Goals;
using CnEndurance.Web.Features.Load;
using CnEndurance.Web.Features.Notifications;
using CnEndurance.Web.Features.Plans;
using CnEndurance.Web.Features.Prescription;
using CnEndurance.Web.Features.Privacy;
using CnEndurance.Web.Features.Zones;
using CnEndurance.Web.Infrastructure;
using CnEndurance.Web.Infrastructure.Auth;
using CnEndurance.Web.Infrastructure.Email;
using CnEndurance.Web.Infrastructure.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Serilog;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    var config = builder.Configuration;

    builder.Services.AddSerilog((sp, lc) => lc
        .ReadFrom.Configuration(config)
        .ReadFrom.Services(sp)
        .Enrich.FromLogContext());

    // ---------- Dados ----------
    var connectionString = config.GetConnectionString("Default")
        ?? throw new InvalidOperationException("ConnectionStrings:Default não configurada.");
    builder.Services.AddDbContext<AppDbContext>(o => o
        .UseNpgsql(connectionString)
        .UseSnakeCaseNamingConvention());
    builder.Services.AddDataProtection().PersistKeysToDbContext<AppDbContext>().SetApplicationName("CnEndurance");

    // ---------- Identity (cookies) ----------
    builder.Services
        .AddIdentity<ApplicationUser, ApplicationRole>(o =>
        {
            o.SignIn.RequireConfirmedEmail = true;
            o.SignIn.RequireConfirmedAccount = true;
            o.User.RequireUniqueEmail = true;
            o.Password.RequiredLength = 8;
            o.Password.RequireNonAlphanumeric = false;
            o.Password.RequireUppercase = false;
            o.Lockout.MaxFailedAccessAttempts = 10;
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders()
        .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>();
    builder.Services.ConfigureApplicationCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.LogoutPath = "/Account/Logout";
        o.AccessDeniedPath = "/Account/AccessDenied";
        o.Cookie.Name = "cn_auth";
        o.SlidingExpiration = true;
        o.ExpireTimeSpan = TimeSpan.FromDays(30);
    });

    // ---------- Infraestrutura compartilhada ----------
    builder.Services.Configure<EmailOptions>(config.GetSection(EmailOptions.Section));
    builder.Services.AddSingleton<SmtpEmailSender>();
    builder.Services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<SmtpEmailSender>());
    builder.Services.AddSingleton<IEmailSender<ApplicationUser>>(sp => sp.GetRequiredService<SmtpEmailSender>());
    builder.Services.AddFileStorage(config);
    builder.Services.Configure<ModalidadesOptions>(config.GetSection(ModalidadesOptions.Section));
    builder.Services.AddSingleton<IModalidades, Modalidades>();
    builder.Services.AddCnAuthorization();
    builder.Services.AddCnRateLimiting(config); // Fase 6: login/cadastro/upload (Infrastructure/ProductionExtensions.cs)
    builder.Services.AddCnTelemetry(config);    // Fase 6: OpenTelemetry (liga com OTEL_EXPORTER_OTLP_ENDPOINT)

    // ---------- Features (cada uma preenche o próprio Add*Feature; não editar esta lista) ----------
    builder.Services
        .AddAccountFeature(config)
        .AddCoachingFeature(config)
        .AddCatalogFeature(config)
        .AddPlansFeature(config)
        .AddPrescriptionFeature(config)
        .AddCalendarFeature(config)
        .AddFeedbackFeature(config)
        .AddGoalsFeature(config)
        .AddLoadFeature(config)
        .AddZonesFeature(config)
        .AddNotificationsFeature(config)
        .AddPrivacyFeature(config);

    // ---------- Web ----------
    builder.Services.AddRazorPages(o =>
    {
        // Tudo exige login por padrão; libere explicitamente o que é público.
        o.Conventions.AuthorizeFolder("/");
        foreach (var page in PublicPages.All) o.Conventions.AllowAnonymousToPage(page);
        o.AddCnRateLimitConventions();
    });
    builder.Services.AddAntiforgery(o => o.HeaderName = "RequestVerificationToken"); // htmx envia o token neste header
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
    });

    builder.Services.AddHealthChecks()
        .AddNpgSql(connectionString, name: "postgres", tags: ["ready"])
        .AddCheck<StorageHealthCheck>("storage", tags: ["ready"]);

    var app = builder.Build();

    if (config.GetValue<bool>("Database:MigrateOnStartup"))
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    app.UseForwardedHeaders();
    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Error");
        app.UseHsts();
    }

    var ptBr = new CultureInfo("pt-BR");
    app.UseRequestLocalization(new RequestLocalizationOptions
    {
        DefaultRequestCulture = new RequestCulture(ptBr),
        SupportedCultures = [ptBr],
        SupportedUICultures = [ptBr],
    });

    if (config.GetValue("UseHttpsRedirection", true)) app.UseHttpsRedirection();
    app.UseSerilogRequestLogging();
    app.UseRouting();
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseRateLimiter();

    // Resposta mínima ("Healthy"/"Unhealthy", 200/503): sem expor componentes nem detalhes da aplicação.
    app.MapHealthChecks("/health").AllowAnonymous();
    app.MapStaticAssets();
    app.MapRazorPages().WithStaticAssets();

    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "A aplicação encerrou inesperadamente");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

public partial class Program;

/// <summary>Páginas acessíveis sem login. Acrescente aqui (ex.: /Convite/Index) se a feature precisar.</summary>
public static class PublicPages
{
    public static readonly string[] All =
    [
        "/Index", "/Error", "/Offline",
        "/Account/Register", "/Account/RegisterConfirmation", "/Account/Login", "/Account/Logout",
        "/Account/ConfirmEmail", "/Account/ResendEmailConfirmation", "/Account/ForgotPassword",
        "/Account/ForgotPasswordConfirmation", "/Account/ResetPassword", "/Account/AccessDenied",
        "/Coaching/InviteAccept", // /convite/{codigo}: visitante vê o treinador e vai para cadastro/login
        "/Privacy/Policy", "/Privacy/Terms", "/Privacy/Deleted",
    ];
}
