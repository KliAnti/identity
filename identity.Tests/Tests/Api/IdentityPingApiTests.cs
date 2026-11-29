using FluentAssertions;
using identity.Grpc;
using Xunit;

namespace Identity.Tests.Tests.Api;

/// <summary>
/// Проверяет gRPC API Identity на запрос Ping.
/// </summary>
[Collection(IdentityApiCollection.Name)]
public sealed class IdentityPingApiTests(IdentityApiFixture fixture)
{
    private readonly global::identity.Grpc.Identity.IdentityClient _client = fixture.CreateGrpcClient(
        channel => new global::identity.Grpc.Identity.IdentityClient(channel));

    /// <summary>Проверяет ответ Ping на валидное сообщение.</summary>
    [Fact]
    public async Task Ping_WhenMessageIsValid_ReturnsPong()
    {
        var request = new PingRequest { Message = "Ping" };
        var response = await _client.PingAsync(request);

        response.Message.Should().Be("Pong");
    }

    /// <summary>Проверяет ответ Ping на произвольное не-Ping сообщение.</summary>
    [Fact]
    public async Task Ping_WhenMessageIsNotPing_ReturnsPong()
    {
        var request = new PingRequest { Message = "32132132132132" };
        var response = await _client.PingAsync(request);

        response.Message.Should().Be("Pong");
    }
}
