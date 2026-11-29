using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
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

        var username = deviceId.ToString("D");
        var clientId = $"urn:va:device:{username}";
        var queuePattern = $"^mqtt-subscription-{Regex.Escape(clientId)}qos[01]$";
        var exchangePattern = $"^{Regex.Escape(_options.Exchange)}$";
        var resourcePattern = $"(?:{exchangePattern}|{queuePattern})";
        var topicBase = $"^devices\\.{Regex.Escape(username)}\\.";

        await PutAsync(
            $"api/users/{EscapePathSegment(username)}",
            new RabbitMqUserRequest(GenerateRandomPassword(), []),
            cancellationToken);

        await PutAsync(
            $"api/topic-permissions/{EscapePathSegment(_options.VirtualHost)}/{EscapePathSegment(username)}",
            new RabbitMqTopicPermissionRequest(
                _options.Exchange,
                $"{topicBase}telemetry(?:\\..*)?$",
                $"{topicBase}commands(?:\\..*)?$"),
            cancellationToken);

        await PutAsync(
            $"api/permissions/{EscapePathSegment(_options.VirtualHost)}/{EscapePathSegment(username)}",
            new RabbitMqResourcePermissionRequest(
                queuePattern,
                resourcePattern,
                resourcePattern),
            cancellationToken);
    }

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

    private static string EscapePathSegment(string value) => Uri.EscapeDataString(value);

    private static string GenerateRandomPassword() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

}