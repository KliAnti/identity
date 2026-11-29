using System.Text.Json.Serialization;

namespace Identity.Tests.Tests.Api;

/// <summary>Ответ OAuth endpoint с access и refresh-токенами.</summary>
internal sealed record TokenResponse
{
    [JsonPropertyName("access_token")]
    public string? AccessToken { get; init; }

    [JsonPropertyName("refresh_token")]
    public string? RefreshToken { get; init; }
}

/// <summary>Ответ OAuth endpoint с кодом ошибки.</summary>
internal sealed record OAuthErrorResponse
{
    [JsonPropertyName("error")]
    public string? Error { get; init; }
}
