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
    GeoLocation? GeoLocation = null);
