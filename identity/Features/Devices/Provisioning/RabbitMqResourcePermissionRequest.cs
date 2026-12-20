using System.Text.Json.Serialization;

namespace Identity.Features.Devices.Provisioning;

/// <summary>Запрос разрешений RabbitMQ для очередей и обменников ресурса устройства.</summary>
internal sealed record RabbitMqResourcePermissionRequest(
    [property: JsonPropertyName("configure")] string Configure,
    [property: JsonPropertyName("write")] string Write,
    [property: JsonPropertyName("read")] string Read);