namespace Identity.Infrastructure.Persistence.Models.DeviceRegistrationCode;

/// <summary>
/// Одноразовый код регистрации устройства и результат его атомарного погашения.
/// </summary>
public sealed class DeviceRegistrationCodeModel
{
    /// <summary>Получает или задаёт идентификатор записи.</summary>
    public Guid Id { get; set; }

    /// <summary>Получает или задаёт идентификатор пользователя-владельца кода.</summary>
    public Guid UserId { get; set; }

    /// <summary>Получает или задаёт SHA-256 hash одноразового кода.</summary>
    public byte[] CodeHash { get; set; } = [];

    /// <summary>Получает или задаёт время создания кода.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Получает или задаёт момент истечения срока действия кода.</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Получает или задаёт момент первого успешного погашения кода.</summary>
    public DateTimeOffset? ConsumedAt { get; set; }

    /// <summary>Получает или задаёт идентификатор созданного устройства.</summary>
    public Guid? DeviceId { get; set; }

    /// <summary>Получает или задаёт SHA-256 fingerprint исходного CSR для безопасного повтора запроса.</summary>
    public string? RequestFingerprint { get; set; }

    /// <summary>Получает или задаёт выданный PEM-сертификат для восстановления ответа.</summary>
    public string? CertificatePem { get; set; }

    /// <summary>Получает или задаёт момент окончания срока действия выданного сертификата.</summary>
    public DateTimeOffset? CertificateNotAfter { get; set; }

    /// <summary>Получает или задаёт момент подтверждения ACL в RabbitMQ.</summary>
    public DateTimeOffset? ProvisionedAt { get; set; }
}