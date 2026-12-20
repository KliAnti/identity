namespace Identity.Features.Devices.Provisioning;

/// <summary>Создаёт и подтверждает ACL устройства в MQTT broker.</summary>
public interface IDeviceAclProvisioner
{
    /// <summary>Идемпотентно настраивает RabbitMQ user, resource permissions и topic permissions.</summary>
    /// <param name="deviceId">UUID зарегистрированного устройства.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task EnsureProvisionedAsync(Guid deviceId, CancellationToken cancellationToken);
}