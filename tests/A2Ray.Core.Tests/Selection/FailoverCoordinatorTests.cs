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

    [Fact]
    public void NextCandidate_DoesNotReturnCurrentNodeAfterExhaustion()
    {
        var current = new ProxyNode("1", "Current", ProxyProtocol.Vless, "a.example", 443, "sub", "vless://a");

        var next = NodeSelector.NextCandidate([current], currentNodeId: current.Id, AppSettings.Defaults);

        Assert.Null(next);
    }

    [Fact]
    public void DecideNext_AutoSwitchDisabledDoesNotSelectCandidateOrUpdate()
    {
        var settings = AppSettings.Defaults with
        {
            HealthCheck = AppSettings.Defaults.HealthCheck with
            {
                AutoSwitchEnabled = false,
                AutoUpdateSubscriptionsEnabled = true
            }
        };
        var candidate = new ProxyNode("2", "Next", ProxyProtocol.Vless, "b.example", 443, "sub", "vless://b");

        var decision = new FailoverCoordinator().DecideNext([candidate], currentNodeId: null, settings);

        Assert.Null(decision.Candidate);
        Assert.False(decision.ShouldUpdateSubscriptions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DecideNext_NoCandidateFollowsAutoUpdateSubscriptionsSetting(bool autoUpdateSubscriptions)
    {
        var settings = AppSettings.Defaults with
        {
            HealthCheck = AppSettings.Defaults.HealthCheck with
            {
                AutoUpdateSubscriptionsEnabled = autoUpdateSubscriptions
            }
        };
        var coordinator = new FailoverCoordinator();

        var decision = coordinator.DecideNext([], currentNodeId: null, settings);

        Assert.Null(decision.Candidate);
        Assert.Equal(autoUpdateSubscriptions, decision.ShouldUpdateSubscriptions);
    }

    [Fact]
    public void DecideNext_ValidCandidateDoesNotUpdateSubscriptions()
    {
        var candidate = new ProxyNode(
            "1",
            "Available",
            ProxyProtocol.Vless,
            "available.example",
            443,
            "sub",
            "vless://available",
            NodeStatus.Unknown,
            null);
        var coordinator = new FailoverCoordinator();

        var decision = coordinator.DecideNext([candidate], currentNodeId: null, AppSettings.Defaults);

        Assert.False(decision.ShouldUpdateSubscriptions);
        Assert.Same(candidate, decision.Candidate);
    }
}
