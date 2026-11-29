using System.Text.Json.Serialization;

namespace Identity.Features.Devices.Provisioning;

internal sealed record RabbitMqResourcePermissionRequest(
    [property: JsonPropertyName("configure")] string Configure,
    [property: JsonPropertyName("write")] string Write,
    [property: JsonPropertyName("read")] string Read);