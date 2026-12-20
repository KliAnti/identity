namespace Identity.Features.Authorization;

/// <summary>Именованные политики authorization для Identity API.</summary>
public static class IdentityAuthorizationPolicies
{
    /// <summary>Политика доступа к API методов аутентифицированного пользователя.</summary>
    public const string Api = "IdentityApi";

    /// <summary>Политика доступа к административным операциям Identity.</summary>
    public const string Admin = "IdentityAdmin";
}