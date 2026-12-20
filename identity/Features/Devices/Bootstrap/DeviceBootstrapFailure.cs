namespace Identity.Features.Devices.Bootstrap;

/// <summary>Описывает безопасно возвращаемые ошибки bootstrap endpoint.</summary>
public enum DeviceBootstrapFailure
{
    /// <summary>Код отсутствует, истёк, уже погашен другим CSR или CSR невалиден.</summary>
    InvalidRegistration,

    /// <summary>Идентификатор устройства уже зарегистрирован.</summary>
    DeviceAlreadyRegistered,

    /// <summary>Временная ошибка provisioning в RabbitMQ.</summary>
    BrokerUnavailable
}