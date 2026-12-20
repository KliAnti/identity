namespace Identity.Features.Devices.Bootstrap;

/// <summary>Проверяет registration code, регистрирует устройство и выпускает certificate.</summary>
public interface IDeviceBootstrapService
{
    /// <summary>Погашает код для одного CSR и настраивает устройство в RabbitMQ.</summary>
    /// <param name="code">Одноразовый registration code.</param>
    /// <param name="csrPem">Подписанный PKCS#10 CSR устройства.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Выданный сертификат, CA certificate и UUID устройства.</returns>
    Task<DeviceBootstrapResult> BootstrapAsync(
        string code,
        string csrPem,
        CancellationToken cancellationToken);
}