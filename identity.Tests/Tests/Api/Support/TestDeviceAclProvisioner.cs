using Identity.Features.Devices.Provisioning;

namespace Identity.Tests.Tests.Api.Support;

/// <summary>Тестовая заглушка provisioner для RabbitMQ ACL в интеграционных тестах Identity.</summary>
internal sealed class TestDeviceAclProvisioner : IDeviceAclProvisioner
{
    /// <summary>Завершает provisioning без внешнего брокера.</summary>
    /// <param name="deviceId">UUID устройства.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public Task EnsureProvisionedAsync(Guid deviceId, CancellationToken cancellationToken) => Task.CompletedTask;
}