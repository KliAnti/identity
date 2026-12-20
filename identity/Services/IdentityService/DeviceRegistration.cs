using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using identity.Grpc;
using Identity.Features.Authorization;
using Identity.Features.Devices.Bootstrap;
using Microsoft.AspNetCore.Authorization;
using OpenIddict.Abstractions;
using System.Security.Claims;

namespace Identity.Services;

public sealed partial class IdentityService
{
    /// <summary>
    /// Создаёт одноразовый код привязки устройства для аутентифицированного пользователя.
    /// </summary>
    [Authorize(Policy = IdentityAuthorizationPolicies.Api)]
    public override async Task<CreateDeviceRegistrationCodeResponse> CreateDeviceRegistrationCode(
        CreateDeviceRegistrationCodeRequest request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = context.GetHttpContext().User;
        var subject = user.FindFirstValue(OpenIddictConstants.Claims.Subject);
        if (!Guid.TryParse(subject, out var userId))
            throw new RpcException(new Status(StatusCode.Unauthenticated, "The user is invalid."));

        var registrationCode = await _deviceRegistrationCodeService.CreateAsync(
            userId,
            _timeProvider.GetUtcNow(),
            context.CancellationToken);

        return new CreateDeviceRegistrationCodeResponse
        {
            Code = registrationCode.Code,
            ExpiresAt = Timestamp.FromDateTimeOffset(registrationCode.ExpiresAt)
        };
    }

    /// <summary>
    /// Погашает код регистрации, регистрирует устройство и выпускает клиентский сертификат.
    /// </summary>
    [AllowAnonymous]
    public override async Task<BootstrapDeviceResponse> BootstrapDevice(
        BootstrapDeviceRequest request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Code)
            || request.Code.Length > 128
            || string.IsNullOrWhiteSpace(request.CsrPem)
            || request.CsrPem.Length > 16_384)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "invalid_registration"));

        try
        {
            var result = await _deviceBootstrapService.BootstrapAsync(
                request.Code,
                request.CsrPem,
                context.CancellationToken);

            return new BootstrapDeviceResponse
            {
                DeviceId = result.DeviceId.ToString(),
                CertificatePem = result.CertificatePem,
                CaCertificatePem = result.CaCertificatePem,
                NotAfter = Timestamp.FromDateTimeOffset(result.NotAfter)
            };
        }
        catch (DeviceBootstrapException exception)
        {
            var status = exception.Failure switch
            {
                DeviceBootstrapFailure.DeviceAlreadyRegistered =>
                    new Status(StatusCode.AlreadyExists, "device_already_registered"),
                DeviceBootstrapFailure.BrokerUnavailable =>
                    new Status(StatusCode.Unavailable, "temporarily_unavailable"),
                _ =>
                    new Status(StatusCode.InvalidArgument, "invalid_registration")
            };
            throw new RpcException(status);
        }
    }
}
