namespace Identity.Features.Devices.Certificates;

/// <summary>Результат выпуска сертификата устройства.</summary>
/// <param name="DeviceId">UUID из URI SAN CSR.</param>
/// <param name="RequestFingerprint">SHA-256 fingerprint открытого ключа CSR.</param>
/// <param name="CertificatePem">Выданный сертификат без закрытого ключа.</param>
/// <param name="CaCertificatePem">Публичный сертификат CA.</param>
/// <param name="NotAfter">Срок окончания действия leaf-сертификата.</param>
public sealed record IssuedDeviceCertificate(
    Guid DeviceId,
    string RequestFingerprint,
    string CertificatePem,
    string CaCertificatePem,
    DateTimeOffset NotAfter);