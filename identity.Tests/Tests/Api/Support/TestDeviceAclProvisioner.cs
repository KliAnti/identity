using Identity.Features.Devices.Provisioning;

namespace Identity.Tests.Tests.Api.Support;

/// <summary>RabbitMQ ACL provisioner fake for Identity integration tests.</summary>
internal sealed class TestDeviceAclProvisioner : IDeviceAclProvisioner
{
    /// <summary>Completes provisioning without an external broker.</summary>
    /// <param name="deviceId">Device UUID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public Task EnsureProvisionedAsync(Guid deviceId, CancellationToken cancellationToken) => Task.CompletedTask;
}