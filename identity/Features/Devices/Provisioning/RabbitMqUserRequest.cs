using System.Text.Json.Serialization;

namespace Identity.Features.Devices.Provisioning;

internal sealed record RabbitMqUserRequest(
    [property: JsonPropertyName("password")] string Password,
    [property: JsonPropertyName("tags")] string[] Tags);