using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using FluentAssertions;
using Grpc.Core;
using identity.Grpc;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Models.DeviceRegistrationCode;
using Identity.Tests.Tests.Api.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Tests.Tests.Api;

/// <summary>Проверяет выдачу одноразового кода и регистрацию device certificate.</summary>
[Collection(IdentityApiCollection.Name)]
public sealed class DeviceRegistrationTests : IAsyncLifetime
{
    private const string TestPassword = "Password123!";
    private readonly IdentityApiFixture _fixture;
    private readonly IdentityApi _identityApi;

    /// <summary>Создаёт gRPC-клиент для тестового хоста Identity.</summary>
    /// <param name="fixture">Общая fixture для интеграционных тестов PostgreSQL.</param>
    public DeviceRegistrationTests(IdentityApiFixture fixture)
    {
        _fixture = fixture;
        _identityApi = new IdentityApi(
            fixture.CreateIdentityApiClient(),
            fixture.CreateGrpcClient(channel => new global::identity.Grpc.Identity.IdentityClient(channel)));
    }

    /// <inheritdoc />
    public Task InitializeAsync() => _fixture.ResetAsync();

    /// <inheritdoc />
    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Требует аутентифицированную учётную запись и сохраняет только хэш пятиминутного кода.</summary>
    [Fact]
    public async Task CreateCode_WhenAuthenticated_BindsCodeToAccountAndStoresOnlyHash()
    {
        var user = await RegisterAndLoginAsync();

        var unauthorizedCall = () => _identityApi.CreateDeviceRegistrationCode(accessToken: "invalid-token");
        await unauthorizedCall.Should().ThrowAsync<RpcException>()
            .Where(exception => exception.StatusCode == StatusCode.Unauthenticated);

        var issued = await _identityApi.CreateDeviceRegistrationCode(user.AccessToken);

        issued.Code.Should().HaveLength(43);
        issued.ExpiresAt.ToDateTimeOffset().Should()
            .BeCloseTo(DateTimeOffset.UtcNow.AddMinutes(5), TimeSpan.FromSeconds(10));

        await using var scope = _fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var stored = await dbContext.DeviceRegistrationCodes.SingleAsync();
        stored.UserId.Should().Be(user.UserId);
        stored.CodeHash.Should().Equal(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(issued.Code)));
        stored.CertificatePem.Should().BeNull();
    }

    /// <summary>Отклоняет просроченные коды и не создаёт устройство.</summary>
    [Fact]
    public async Task Bootstrap_WhenCodeExpired_RejectsRequest()
    {
        var user = await RegisterAndLoginAsync();
        var code = await _identityApi.CreateDeviceRegistrationCode(user.AccessToken);
        int deviceCountBeforeBootstrap;

        await using (var scope = _fixture.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            deviceCountBeforeBootstrap = await dbContext.Devices.CountAsync();
            var stored = await dbContext.DeviceRegistrationCodes.SingleAsync();
            stored.ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1);
            await dbContext.SaveChangesAsync();
        }

        var bootstrapCall = () => _identityApi.BootstrapDevice(code.Code, Guid.NewGuid().ToString("D"));
        await bootstrapCall.Should().ThrowAsync<RpcException>()
            .Where(exception => exception.StatusCode == StatusCode.InvalidArgument);

        await using var resultScope = _fixture.Services.CreateAsyncScope();
        var resultContext = resultScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        (await resultContext.Devices.CountAsync()).Should().Be(deviceCountBeforeBootstrap);
    }

    /// <summary>Регистрирует устройство и разрешает повторный запрос только с идентичным CSR для восстановления ответа.</summary>
    [Fact]
    public async Task Bootstrap_WhenCodeIsValid_RegistersDeviceAndRejectsDifferentCsrReplay()
    {
        var user = await RegisterAndLoginAsync();
        var supersededCode = await _identityApi.CreateDeviceRegistrationCode(user.AccessToken);
        var code = await _identityApi.CreateDeviceRegistrationCode(user.AccessToken);
        var csr = Guid.NewGuid().ToString("D");

        var supersededCall = () => _identityApi.BootstrapDevice(supersededCode.Code, Guid.NewGuid().ToString("D"));
        await supersededCall.Should().ThrowAsync<RpcException>()
            .Where(exception => exception.StatusCode == StatusCode.InvalidArgument);

        var issued = await _identityApi.BootstrapDevice(code.Code, csr);

        issued.DeviceId.Should().Be(Guid.Parse(csr).ToString());
        issued.CertificatePem.Should().Be($"test-device-certificate:{csr}");
        issued.CaCertificatePem.Should().Be("test-ca-certificate");

        var retried = await _identityApi.BootstrapDevice(code.Code, csr);
        retried.CertificatePem.Should().Be(issued.CertificatePem);

        var differentCsrReplayCall = () => _identityApi.BootstrapDevice(code.Code, Guid.NewGuid().ToString("D"));
        await differentCsrReplayCall.Should().ThrowAsync<RpcException>()
            .Where(exception => exception.StatusCode == StatusCode.InvalidArgument);

        await using var scope = _fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var device = await dbContext.Devices.SingleAsync(candidate => candidate.Id == Guid.Parse(issued.DeviceId));
        device.Id.Should().Be(Guid.Parse(issued.DeviceId));
        device.UserId.Should().Be(user.UserId);

        var storedCode = await dbContext.DeviceRegistrationCodes.SingleAsync();
        storedCode.ConsumedAt.Should().NotBeNull();
        storedCode.ProvisionedAt.Should().NotBeNull();
        storedCode.CertificatePem.Should().Be(issued.CertificatePem);
    }

    /// <summary>Разрешает только одному конкурентному bootstrap-запросу потребить код регистрации.</summary>
    [Fact]
    public async Task Bootstrap_WhenRequestsRace_ConsumesCodeOnlyOnce()
    {
        var user = await RegisterAndLoginAsync();
        var code = await _identityApi.CreateDeviceRegistrationCode(user.AccessToken);

        var firstRequest = _identityApi.BootstrapDevice(code.Code, Guid.NewGuid().ToString("D"));
        var secondRequest = _identityApi.BootstrapDevice(code.Code, Guid.NewGuid().ToString("D"));

        var results = await Task.WhenAll(
            TryAsync(firstRequest),
            TryAsync(secondRequest));

        results.Count(result => result.IsSuccess).Should().Be(1);
        results.Count(result => !result.IsSuccess).Should().Be(1);

        await using var scope = _fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        (await dbContext.Devices.CountAsync()).Should().Be(2);
    }

    private async Task<(Guid UserId, string AccessToken)> RegisterAndLoginAsync()
    {
        var email = $"device-{Guid.NewGuid():N}@example.test";
        var registration = await _identityApi.Register(email, TestPassword);
        var userId = Guid.Parse(registration.UserId);

        using var response = await _identityApi.PasswordLogin(email, TestPassword, Guid.NewGuid());
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var tokens = await response.Content.ReadFromJsonAsync<DeviceRegistrationTokenResponse>();
        tokens.Should().NotBeNull();
        tokens!.AccessToken.Should().NotBeNullOrWhiteSpace();

        return (userId, tokens.AccessToken!);
    }

    private static async Task<DeviceRegistrationCallResult<T>> TryAsync<T>(Task<T> task)
    {
        try
        {
            return DeviceRegistrationCallResult<T>.Success(await task);
        }
        catch (RpcException)
        {
            return DeviceRegistrationCallResult<T>.Failure();
        }
    }
}
