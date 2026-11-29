using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace Identity.Features.Authentication;

/// <summary>Обнаруживает повторное использование refresh-токена и отзывает затронутую сессию.</summary>
public sealed class RefreshTokenReplayHandler(SessionRevocationService sessionRevocation)
    : IOpenIddictServerHandler<OpenIddictServerEvents.ProcessAuthenticationContext>
{
    /// <summary>Проверяет authentication context и отзывает сессию при повторном использовании refresh-токена.</summary>
    /// <param name="context">Контекст обработки authentication-запроса OpenIddict.</param>
    public async ValueTask HandleAsync(OpenIddictServerEvents.ProcessAuthenticationContext context)
    {
        if (context.Request is null || !context.Request.IsRefreshTokenGrantType())
            return;

        await sessionRevocation.RevokeReusedRefreshTokenAsync(
            context.RefreshToken,
            context.CancellationToken);
    }
}
