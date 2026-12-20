using Identity.Features.Devices.Certificates;

namespace Identity.Tests.Tests.Api.Support;

/// <summary>Тестовая заглушка издателя сертификатов устройства для интеграционных тестов Identity.</summary>
internal sealed class TestDeviceCertificateIssuer : IDeviceCertificateIssuer
{
    /// <summary>Возвращает детерминированный публичный сертификат CA заглушки.</summary>
    public string AuthorityCertificatePem => "test-ca-certificate";

    /// <summary>Проверяет тестовый текст CSR и возвращает детерминированный отпечаток публичного ключа.</summary>
    /// <param name="csrPem">Тестовое значение, закодированное как UUID устройства.</param>
    public string GetRequestFingerprint(string csrPem) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Guid.Parse(csrPem).ToByteArray()));

    /// <summary>Возвращает детерминированный ответ с сертификатом для тестового устройства.</summary>
    /// <param name="csrPem">Тестовое значение, закодированное как UUID устройства.</param>
    /// <param name="now">Текущее время в UTC.</param>
    public IssuedDeviceCertificate Issue(string csrPem, DateTimeOffset now)
    {
        var deviceId = Guid.Parse(csrPem);
        return new IssuedDeviceCertificate(
            deviceId,
            GetRequestFingerprint(csrPem),
            $"test-device-certificate:{deviceId:D}",
            AuthorityCertificatePem,
            now.AddDays(90));
    }
}