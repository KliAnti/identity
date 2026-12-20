using Grpc.Core;
using identity.Grpc;
using Identity.Tests.Tests.Routes;
using TestFramework.Http;
using IdentityGrpcClient = global::identity.Grpc.Identity.IdentityClient;

namespace Identity.Tests.Tests.Api;

/// <summary>Высокоуровневые операции Identity HTTP API.</summary>
public sealed class IdentityApi
{
    private readonly ApiClient _client;
    private readonly IdentityGrpcClient _grpcClient;

    /// <summary>Создаёт integration wrapper для HTTP и gRPC вызовов Identity.</summary>
    /// <param name="client">HTTP-клиент TestServer.</param>
    /// <param name="grpcClient">gRPC-клиент Identity.</param>
    public IdentityApi(ApiClient client, IdentityGrpcClient grpcClient)
    {
        _client = client;
        _grpcClient = grpcClient;
    }

    /// <summary>Регистрирует пользователя через gRPC Identity API.</summary>
    /// <param name="email">Электронная почта.</param>
    /// <param name="password">Пароль.</param>
    public Task<RegisterResponse> Register(string email, string password)
    {
        return _grpcClient.RegisterAsync(new RegisterRequest { Email = email, Password = password }).ResponseAsync;
    }

    /// <summary>Авторизация по паролю.</summary>
    /// <param name="email">Электронная почта.</param>
    /// <param name="password">Пароль.</param>
    /// <param name="deviceId">Идентификатор устройства.</param>
    /// <summary>Выполняет password grant для указанного пользователя и device ID.</summary>
    public Task<HttpResponseMessage> PasswordLogin(string email, string password, Guid deviceId)
    {
        return _client.PostForm(IdentityRoutes.Token,
        [
            new("grant_type", "password"),
            new("username", email),
            new("password", password),
            new("scope", "api offline_access"),
            new("device_id", deviceId.ToString()),
            new("client_id", "va-native")
        ]);
    }

    /// <summary>Обновление токена доступа.</summary>
    /// <param name="refreshToken">Токен обновления.</param>
    /// <summary>Выполняет refresh grant по refresh-токену.</summary>
    public Task<HttpResponseMessage> Refresh(string refreshToken)
    {
        return _client.PostForm(IdentityRoutes.Token,
        [
            new("grant_type", "refresh_token"),
            new("refresh_token", refreshToken),
            new("scope", "api offline_access"),
            new("client_id", "va-native")
        ]);
    }

    /// <summary>Выход из системы.</summary>
    /// <param name="accessToken">Токен доступа.</param>
    /// <summary>Отзывает сессию текущего устройства по access-токену.</summary>
    public Task<LogoutResponse> Logout(string accessToken)
    {
        return _grpcClient.LogoutAsync(new LogoutRequest(), CreateAuthorizationMetadata(accessToken)).ResponseAsync;
    }

    /// <summary>Выход из системы на всех устройствах.</summary>
    /// <param name="accessToken">Токен доступа.</param>
    /// <summary>Отзывает все сессии пользователя по access-токену.</summary>
    public Task<LogoutResponse> LogoutAll(string accessToken)
    {
        return _grpcClient.LogoutAllAsync(new LogoutRequest(), CreateAuthorizationMetadata(accessToken)).ResponseAsync;
    }

    /// <summary>Создаёт одноразовый код привязки нового устройства.</summary>
    /// <param name="accessToken">Токен доступа.</param>
    public Task<CreateDeviceRegistrationCodeResponse> CreateDeviceRegistrationCode(string accessToken)
    {
        return _grpcClient
            .CreateDeviceRegistrationCodeAsync(
                new CreateDeviceRegistrationCodeRequest(),
                CreateAuthorizationMetadata(accessToken))
            .ResponseAsync;
    }

    /// <summary>Регистрирует устройство по registration code и CSR.</summary>
    /// <param name="code">Код регистрации.</param>
    /// <param name="csrPem">CSR в формате PEM.</param>
    public Task<BootstrapDeviceResponse> BootstrapDevice(string code, string csrPem)
    {
        return _grpcClient
            .BootstrapDeviceAsync(new BootstrapDeviceRequest { Code = code, CsrPem = csrPem })
            .ResponseAsync;
    }

    private static Metadata CreateAuthorizationMetadata(string accessToken)
    {
        return new Metadata { { "Authorization", $"Bearer {accessToken}" } };
    }
}
