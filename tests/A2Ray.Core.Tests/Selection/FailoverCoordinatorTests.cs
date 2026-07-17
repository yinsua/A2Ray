using A2Ray.Core.Geo;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.Selection;
using Xunit;

namespace A2Ray.Core.Tests.Selection;

public sealed class FailoverCoordinatorTests
{
    [Fact]
    public void NextCandidate_SkipsUnavailableAndLocationBlockedNodes()
    {
        var nodes = new[]
        {
            new ProxyNode("1", "Bad", ProxyProtocol.Vless, "bad.example", 443, "sub", "vless://bad", NodeStatus.Unavailable, new GeoLocation("美国", "纽约州", "纽约")),
            new ProxyNode("2", "Blocked", ProxyProtocol.Vless, "blocked.example", 443, "sub", "vless://blocked", NodeStatus.Unknown, new GeoLocation("日本", "东京", "东京")),
            new ProxyNode("3", "Allowed", ProxyProtocol.Vless, "ok.example", 443, "sub", "vless://ok", NodeStatus.Unknown, new GeoLocation("美国", "加州", "洛杉矶"))
        };
        var settings = AppSettings.Defaults with
        {
            LocationRestrictionEnabled = true,
            AllowedLocations = [new GeoLocation("美国", "加州", null)]
        };

        var next = NodeSelector.NextCandidate(nodes, currentNodeId: "1", settings);

        Assert.NotNull(next);
        Assert.Equal("3", next.Id);
    }

    [Fact]
    public void NextCandidate_ReturnsNullWhenNoNodeMatches()
    {
        var nodes = new[]
        {
            new ProxyNode("1", "UnknownGeo", ProxyProtocol.Vless, "a.example", 443, "sub", "vless://a", NodeStatus.Unknown, null)
        };
        var settings = AppSettings.Defaults with
        {
            LocationRestrictionEnabled = true,
            AllowedLocations = [new GeoLocation("美国", null, null)]
        };

        var next = NodeSelector.NextCandidate(nodes, currentNodeId: "1", settings);

        Assert.Null(next);
    }
}
