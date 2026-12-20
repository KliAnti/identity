using System.Text.Json.Serialization;

namespace Identity.Features.Devices.Provisioning;

/// <summary>Запрос создания RabbitMQ-пользователя для provisioning устройства.</summary>
internal sealed record RabbitMqUserRequest(
    [property: JsonPropertyName("password")] string Password,
    [property: JsonPropertyName("tags")] string[] Tags);