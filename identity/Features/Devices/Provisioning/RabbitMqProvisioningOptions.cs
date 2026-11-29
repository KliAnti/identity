namespace Identity.Features.Devices.Provisioning;

/// <summary>Настройки внутреннего RabbitMQ Management API.</summary>
public sealed class RabbitMqProvisioningOptions
{
    /// <summary>Получает или задаёт базовый URL Management API.</summary>
    public Uri? ManagementUri { get; set; }

    /// <summary>Получает или задаёт имя отдельной служебной учётной записи.</summary>
    public string? Username { get; set; }

    /// <summary>Получает или задаёт путь к secret-файлу пароля служебной учётной записи.</summary>
    public string? PasswordFile { get; set; }

    /// <summary>Получает или задаёт RabbitMQ virtual host.</summary>
    public string VirtualHost { get; set; } = "/";

    /// <summary>Получает или задаёт topic exchange для MQTT.</summary>
    public string Exchange { get; set; } = "amq.topic";
}