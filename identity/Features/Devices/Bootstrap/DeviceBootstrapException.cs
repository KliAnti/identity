namespace Identity.Features.Devices.Bootstrap;

/// <summary>Ошибка device bootstrap с кодом для HTTP mapping.</summary>
/// <param name="failure">Безопасная категория ошибки.</param>
/// <param name="innerException">Первичная ошибка валидации или внешнего сервиса.</param>
public sealed class DeviceBootstrapException(DeviceBootstrapFailure failure, Exception? innerException = null)
    : Exception("Device bootstrap failed.", innerException)
{
    /// <summary>Получает безопасную категорию ошибки.</summary>
    public DeviceBootstrapFailure Failure { get; } = failure;
}