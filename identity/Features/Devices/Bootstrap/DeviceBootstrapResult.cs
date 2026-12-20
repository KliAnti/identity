namespace Identity.Features.Devices.Bootstrap;

/// <summary>Данные для установки клиентской идентичности на устройство.</summary>
/// <param name="DeviceId">UUID зарегистрированного устройства.</param>
/// <param name="CertificatePem">Сертификат устройства без закрытого ключа.</param>
/// <param name="CaCertificatePem">Публичный certificate CA.</param>
/// <param name="NotAfter">Срок действия device certificate.</param>
public sealed record DeviceBootstrapResult(
    Guid DeviceId,
    string CertificatePem,
    string CaCertificatePem,
    DateTimeOffset NotAfter);