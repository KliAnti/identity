using System.Text.RegularExpressions;

namespace Identity.Features.Devices.Provisioning;

/// <summary>Готовит RabbitMQ user, permissions и URL для provisioning ACL устройства.</summary>
internal sealed record RabbitMqAclProvisioningSpec
{
    private RabbitMqAclProvisioningSpec(
        string username,
        string exchange,
        string queuePattern,
        string resourcePattern,
        string topicWritePattern,
        string topicReadPattern)
    {
        Username = username;
        Exchange = exchange;
        QueuePattern = queuePattern;
        ResourcePattern = resourcePattern;
        TopicWritePattern = topicWritePattern;
        TopicReadPattern = topicReadPattern;
    }

    public string Username { get; }
    public string Exchange { get; }
    public string QueuePattern { get; }
    public string ResourcePattern { get; }
    public string TopicWritePattern { get; }
    public string TopicReadPattern { get; }

    public string UserUri => $"api/users/{EscapePathSegment(Username)}";

    public string TopicPermissionsUri { get; init; } = string.Empty;

    public string ResourcePermissionsUri { get; init; } = string.Empty;

    /// <summary>Создаёт ACL specification для UUID устройства и настроенного virtual host.</summary>
    public static RabbitMqAclProvisioningSpec Create(
        Guid deviceId,
        RabbitMqProvisioningOptions options)
    {
        var username = deviceId.ToString("D");
        var clientId = $"urn:va:device:{username}";
        var queuePattern = $"^mqtt-subscription-{Regex.Escape(clientId)}qos[01]$";
        var exchangePattern = $"^{Regex.Escape(options.Exchange)}$";
        var resourcePattern = $"(?:{exchangePattern}|{queuePattern})";
        var topicBase = $"^devices\\.{Regex.Escape(username)}\\.";

        return new RabbitMqAclProvisioningSpec(
            username,
            options.Exchange,
            queuePattern,
            resourcePattern,
            $"{topicBase}telemetry(?:\\..*)?$",
            $"{topicBase}commands(?:\\..*)?$")
        {
            TopicPermissionsUri = $"api/topic-permissions/{EscapePathSegment(options.VirtualHost)}/{EscapePathSegment(username)}",
            ResourcePermissionsUri = $"api/permissions/{EscapePathSegment(options.VirtualHost)}/{EscapePathSegment(username)}"
        };
    }

    private static string EscapePathSegment(string value) => Uri.EscapeDataString(value);
}
