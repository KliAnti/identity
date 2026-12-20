namespace Identity.Features.Devices.Registration;

/// <summary>Одноразовый секрет и срок его действия.</summary>
/// <param name="Code">Base64URL-код, который устройство предъявляет при bootstrap.</param>
/// <param name="ExpiresAt">Момент истечения кода.</param>
public sealed record DeviceRegistrationCode(string Code, DateTimeOffset ExpiresAt);