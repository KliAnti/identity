using Grpc.Core;
using identity.Grpc;
using Microsoft.AspNetCore.Authorization;

namespace Identity.Services;

public sealed partial class IdentityService
{
    /// <summary>
    /// Обрабатывает запрос Ping, записывает полученное сообщение в лог и возвращает Pong.
    /// </summary>
    [AllowAnonymous]
    public override Task<PongResponse> Ping(PingRequest request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        _logger.LogInformation("Received ping: {Message}", request.Message);
        return Task.FromResult(new PongResponse { Message = "Pong" });
    }
}
