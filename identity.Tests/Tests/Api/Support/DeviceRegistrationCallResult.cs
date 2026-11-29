namespace Identity.Tests.Tests.Api.Support;

/// <summary>Результат попытки gRPC bootstrap-вызова для race-тестов.</summary>
internal sealed record DeviceRegistrationCallResult<T>(bool IsSuccess, T? Value = default)
{
    /// <summary>Создаёт успешный результат с response value.</summary>
    public static DeviceRegistrationCallResult<T> Success(T value) => new(true, value);

    /// <summary>Создаёт неуспешный результат для ожидаемого gRPC exception.</summary>
    public static DeviceRegistrationCallResult<T> Failure() => new(false);
}