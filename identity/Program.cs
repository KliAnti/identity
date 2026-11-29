using Serilog;
using Serilog.Enrichers.Span;
using identity.Grpc;
using Identity.Features.Authorization;
using Identity.Infrastructure.Persistence;
using Identity.Services;
using Identity.Features.Authentication;
using Identity.Features.Authentication.LoginAttemptRateLimiting;
using Identity.Features.Devices.Bootstrap;
using Identity.Features.Devices.Certificates;
using Identity.Features.Devices.Provisioning;
using Identity.Features.Devices.Registration;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((_, loggerConfiguration) =>
    loggerConfiguration
        .Enrich.FromLogContext()
        .Enrich.WithSpan()
        .WriteTo.Console(
            outputTemplate: "{Timestamp:HH:mm:ss} [{Level:u3}] [{TraceId}] {Message:lj}{NewLine}{Exception}"));

builder.Services.AddGrpc(options =>
    options.Interceptors.Add<TraceIdInterceptor>());
builder.Services.AddIdentityPersistence(builder.Configuration);
builder.Services.AddIdentityOpenIddict(builder.Configuration, builder.Environment);
builder.Services.AddSingleton<LoginAttemptRateLimiter>();
builder.Services.AddGrpcHealthChecks();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<IdentityDbContext>("postgresql")
    .AddCheck("identity", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy());
builder.Services.AddScoped<IdentityService>();
builder.Services.AddScoped<SessionRevocationService>();
builder.Services.AddScoped<RefreshTokenReplayHandler>();
builder.Services.AddScoped<IDeviceRegistrationCodeService, DeviceRegistrationCodeService>();
builder.Services.AddScoped<IDeviceBootstrapService, DeviceBootstrapService>();
builder.Services.AddSingleton<IDeviceCertificateIssuer, DeviceCertificateIssuer>();
builder.Services.Configure<RabbitMqProvisioningOptions>(builder.Configuration.GetSection("RabbitMq"));
builder.Services.AddHttpClient<IDeviceAclProvisioner, RabbitMqDeviceAclProvisioner>(client =>
    client.Timeout = TimeSpan.FromSeconds(5));
if (!builder.Environment.IsEnvironment("Testing"))
    builder.Services.AddHostedService<DeviceAclProvisioningBackgroundService>();
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

if (!app.Environment.IsEnvironment("Testing"))
{
    _ = app.Services.GetRequiredService<IDeviceCertificateIssuer>();
    _ = app.Services.GetRequiredService<IDeviceAclProvisioner>();

    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
    await dbContext.Database.MigrateAsync();

    if (builder.Configuration.GetValue("OpenIddict:InitializeClient", true))
    {
        await app.Services.InitializeOpenIddictClientAsync();
    }
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGrpcService<IdentityService>()
    .RequireAuthorization(IdentityAuthorizationPolicies.Api);
app.MapGrpcHealthChecksService();
app.MapPasswordTokenEndpoint();

app.Run();
