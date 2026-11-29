using System.Security.Claims;
using Grpc.Core;
using identity.Grpc;
using Identity.Features.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace Identity.Services;

public sealed partial class IdentityService
{
    /// <summary>Отзывает сессию текущего устройства.</summary>
    [Authorize(Policy = IdentityAuthorizationPolicies.Api)]
    public override async Task<LogoutResponse> Logout(LogoutRequest request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = context.GetHttpContext().User;
        var subject = user.FindFirstValue(OpenIddictConstants.Claims.Subject);
        var sid = user.FindFirstValue("sid");

        if (!Guid.TryParse(subject, out var userId) || !Guid.TryParse(sid, out var sessionId))
            throw new RpcException(new Status(StatusCode.Unauthenticated, "The user or session is invalid."));

        var session = await _dbContext.Sessions
            .SingleOrDefaultAsync(candidate => candidate.Id == sessionId, context.CancellationToken);

        if (session is null || session.RevokedAt is not null)
            return new LogoutResponse();

        var device = await _dbContext.Devices
            .SingleOrDefaultAsync(candidate => candidate.Id == session.DeviceId, context.CancellationToken);

        if (device is null || device.UserId != userId)
            throw new RpcException(new Status(StatusCode.Unauthenticated, "The session does not belong to the user."));

        await _sessionRevocation.RevokeSessionAsync(sessionId, subject, context.CancellationToken);
        return new LogoutResponse();
    }

    /// <summary>Отзывает все сессии и токены пользователя.</summary>
    [Authorize(Policy = IdentityAuthorizationPolicies.Api)]
    public override async Task<LogoutResponse> LogoutAll(LogoutRequest request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = context.GetHttpContext().User;
        var subject = user.FindFirstValue(OpenIddictConstants.Claims.Subject);
        if (!Guid.TryParse(subject, out var userId))
            throw new RpcException(new Status(StatusCode.Unauthenticated, "The user is invalid."));

        await _sessionRevocation.RevokeAllForUserAsync(userId, subject, context.CancellationToken);
        return new LogoutResponse();
    }
}
