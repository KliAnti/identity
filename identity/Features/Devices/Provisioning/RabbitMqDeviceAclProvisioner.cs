using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Identity.Features.Devices.Provisioning;

/// <summary>Provisioner через RabbitMQ Management HTTP API.</summary>
public sealed class RabbitMqDeviceAclProvisioner : IDeviceAclProvisioner
{
    private readonly HttpClient _httpClient;
    private readonly RabbitMqProvisioningOptions _options;

    /// <summary>Создаёт HTTP API client и загружает отдельный management secret.</summary>
    /// <param name="httpClient">HTTP client внутренней сети.</param>
    /// <param name="options">Настройки broker API.</param>
    public RabbitMqDeviceAclProvisioner(
        HttpClient httpClient,
        IOptions<RabbitMqProvisioningOptions> options)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);

        _httpClient = httpClient;
        _options = options.Value;

        if (_options.ManagementUri is null || !_options.ManagementUri.IsAbsoluteUri
            || _options.ManagementUri.Scheme is not ("http" or "https")
            || string.IsNullOrWhiteSpace(_options.Username)
            || string.IsNullOrWhiteSpace(_options.PasswordFile))
            throw new InvalidOperationException("RabbitMQ Management API configuration is incomplete.");

        var password = File.ReadAllText(_options.PasswordFile).TrimEnd('\r', '\n');
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.Username}:{password}"));
        _httpClient.BaseAddress = EnsureTrailingSlash(_options.ManagementUri);
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);
    }

    /// <inheritdoc />
    public async Task EnsureProvisionedAsync(Guid deviceId, CancellationToken cancellationToken)
    {
        if (deviceId == Guid.Empty)
            throw new ArgumentException("A valid device identifier is required.", nameof(deviceId));

        var spec = RabbitMqAclProvisioningSpec.Create(deviceId, _options);

        await ProvisionUserAsync(spec, cancellationToken);
        await ProvisionTopicPermissionsAsync(spec, cancellationToken);
        await ProvisionResourcePermissionsAsync(spec, cancellationToken);
    }

    private Task ProvisionUserAsync(RabbitMqAclProvisioningSpec spec, CancellationToken cancellationToken) =>
        PutAsync(
            spec.UserUri,
            new RabbitMqUserRequest(GenerateRandomPassword(), []),
            cancellationToken);

    private Task ProvisionTopicPermissionsAsync(RabbitMqAclProvisioningSpec spec, CancellationToken cancellationToken) =>
        PutAsync(
            spec.TopicPermissionsUri,
            new RabbitMqTopicPermissionRequest(
                spec.Exchange,
                spec.TopicWritePattern,
                spec.TopicReadPattern),
            cancellationToken);

    private Task ProvisionResourcePermissionsAsync(RabbitMqAclProvisioningSpec spec, CancellationToken cancellationToken) =>
        PutAsync(
            spec.ResourcePermissionsUri,
            new RabbitMqResourcePermissionRequest(
                spec.QueuePattern,
                spec.ResourcePattern,
                spec.ResourcePattern),
            cancellationToken);

    private async Task PutAsync<TRequest>(
        string relativeUri,
        TRequest request,
        CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PutAsJsonAsync(relativeUri, request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private static Uri EnsureTrailingSlash(Uri uri) =>
        uri.AbsoluteUri.EndsWith("/", StringComparison.Ordinal) ? uri : new Uri(uri.AbsoluteUri + "/");

    private static string GenerateRandomPassword() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

}