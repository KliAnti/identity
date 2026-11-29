namespace Identity.Tests.Tests.Api.Support;

internal sealed record DeviceRegistrationCallResult<T>(bool IsSuccess, T? Value = default)
{
    public static DeviceRegistrationCallResult<T> Success(T value) => new(true, value);
    public static DeviceRegistrationCallResult<T> Failure() => new(false);
}