using A2Ray.Core.Nodes;
using A2Ray.Core.Subscriptions;

namespace A2Ray.Core.Persistence;

public sealed record AppState(
    AppSettings Settings,
    IReadOnlyList<Subscription> Subscriptions,
    IReadOnlyList<ProxyNode> Nodes,
    string? ActiveNodeId)
{
    public static AppState Empty { get; } = new(
        AppSettings.Defaults,
        Array.Empty<Subscription>(),
        Array.Empty<ProxyNode>(),
        ActiveNodeId: null);
}
