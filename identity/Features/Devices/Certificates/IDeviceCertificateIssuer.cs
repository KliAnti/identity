namespace Identity.Features.Devices.Certificates;

/// <summary>Создаёт короткоживущие клиентские сертификаты устройств из подписанных CSR.</summary>
public interface IDeviceCertificateIssuer
{
    /// <summary>Получает публичный certificate отдельно сконфигурированного device CA.</summary>
    string AuthorityCertificatePem { get; }

    /// <summary>Проверяет подпись CSR, профиль ключа и идентификатор устройства.</summary>
    /// <param name="csrPem">Подписанный PKCS#10 CSR в PEM-формате.</param>
    /// <returns>SHA-256 fingerprint открытого ключа.</returns>
    string GetRequestFingerprint(string csrPem);

    /// <summary>Проверяет CSR и выпускает сертификат для идентификатора устройства из URI SAN.</summary>
    /// <param name="csrPem">Подписанный PKCS#10 CSR в PEM-формате.</param>
    /// <param name="now">Текущее время UTC.</param>
    /// <returns>Сертификат устройства, сертификат CA и fingerprint открытого ключа.</returns>
    IssuedDeviceCertificate Issue(string csrPem, DateTimeOffset now);
}