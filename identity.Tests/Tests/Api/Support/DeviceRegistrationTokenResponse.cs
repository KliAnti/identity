using System.Text.Json.Serialization;

namespace Identity.Tests.Tests.Api.Support;

internal sealed record DeviceRegistrationTokenResponse
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; init; }
}