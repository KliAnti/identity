using System.Text.Json.Serialization;

namespace Identity.Tests.Tests.Api.Support;

/// <summary>Ответ password login для device-registration тестов.</summary>
internal sealed record DeviceRegistrationTokenResponse
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; init; }
}