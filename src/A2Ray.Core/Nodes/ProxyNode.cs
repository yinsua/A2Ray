using A2Ray.Core.Geo;

namespace A2Ray.Core.Nodes;

public sealed record ProxyNode(
    string Id,
    string Name,
    ProxyProtocol Protocol,
    string Host,
    int Port,
    string SubscriptionId,
    string RawLink,
    NodeStatus Status = NodeStatus.Unknown,
    GeoLocation? GeoLocation = null,
    string? Credential = null,
    string? Encryption = null,
    int AlterId = 0,
    string Network = "tcp",
    string? Path = null,
    string? HostHeader = null,
    string? Security = null,
    string? ServerName = null,
    string? Flow = null,
    string? Fingerprint = null,
    string? PublicKey = null,
    string? ShortId = null);
