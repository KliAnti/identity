using System.Text.Json.Serialization;

namespace Identity.Tests.Tests.Api;

internal sealed record LoginResult(
    HttpResponseMessage Response,
    string AccessToken,
    string RefreshToken);

internal sealed record TokenResponse
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; init; }

    [JsonPropertyName("refresh_token")]
    public string? RefreshToken { get; init; }
}

internal sealed record OAuthErrorResponse
{
    [JsonPropertyName("error")]
    public string? Error { get; init; }
}
