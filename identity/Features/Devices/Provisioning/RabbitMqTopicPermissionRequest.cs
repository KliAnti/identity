using System.Text.Json.Serialization;

namespace Identity.Features.Devices.Provisioning;

/// <summary>Запрос permissions RabbitMQ для topic exchange устройства.</summary>
internal sealed record RabbitMqTopicPermissionRequest(
    [property: JsonPropertyName("exchange")] string Exchange,
    [property: JsonPropertyName("write")] string Write,
    [property: JsonPropertyName("read")] string Read);