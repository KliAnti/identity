namespace Identity.Features.Devices.Registration;

/// <summary>Создаёт короткоживущие одноразовые коды привязки устройств.</summary>
public interface IDeviceRegistrationCodeService
{
    /// <summary>Создаёт код, связанный с конкретным пользователем.</summary>
    /// <param name="userId">Идентификатор авторизованного пользователя.</param>
    /// <param name="now">Текущее время UTC.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Секрет кода и срок его действия.</returns>
    Task<DeviceRegistrationCode> CreateAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);
}