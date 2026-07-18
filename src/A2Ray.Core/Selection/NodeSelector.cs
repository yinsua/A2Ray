using A2Ray.Core.Geo;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;

namespace A2Ray.Core.Selection;

public static class NodeSelector
{
    public static ProxyNode? NextCandidate(
        IReadOnlyList<ProxyNode> nodes,
        string? currentNodeId,
        AppSettings settings)
    {
        if (nodes.Count == 0)
        {
            return null;
        }

        var start = string.IsNullOrWhiteSpace(currentNodeId)
            ? -1
            : Array.FindIndex(nodes.ToArray(), node => node.Id == currentNodeId);
        var candidateCount = start >= 0 ? nodes.Count - 1 : nodes.Count;

        for (var offset = 1; offset <= candidateCount; offset++)
        {
            var index = (start + offset + nodes.Count) % nodes.Count;
            var node = nodes[index];
            if (node.Status == NodeStatus.Unavailable)
            {
                continue;
            }

            if (!LocationPolicy.IsAllowed(
                    node.GeoLocation,
                    settings.LocationRestrictionEnabled,
                    settings.AllowedLocations))
            {
                continue;
            }

            return node;
        }

        return null;
    }
}
