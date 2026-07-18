using A2Ray.Core.Nodes;

namespace A2Ray.App.ViewModels;

public sealed record NodeRowViewModel(
    string Id,
    string Name,
    string Protocol,
    string Host,
    int Port,
    string Status,
    string Location,
    bool IsActive)
{
    public static NodeRowViewModel FromNode(ProxyNode node, string? activeNodeId)
    {
        var location = node.GeoLocation is null
            ? "未知"
            : string.Join(" - ", new[] { node.GeoLocation.Country, node.GeoLocation.Region, node.GeoLocation.City }.Where(part => !string.IsNullOrWhiteSpace(part)));

        return new NodeRowViewModel(
            node.Id,
            node.Name,
            node.Protocol.ToString(),
            node.Host,
            node.Port,
            node.Status.ToString(),
            location,
            node.Id == activeNodeId);
    }
}
