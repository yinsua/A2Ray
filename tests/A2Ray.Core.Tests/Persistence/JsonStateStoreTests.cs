using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.Health;
using A2Ray.Core.Routing;
using A2Ray.Core.Subscriptions;
using Xunit;

namespace A2Ray.Core.Tests.Persistence;

public sealed class JsonStateStoreTests
{
    [Fact]
    public async Task LoadAsync_ReturnsEmptyStateWhenFileDoesNotExist()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "state.json");
        var store = new JsonStateStore(path);

        var state = await store.LoadAsync(CancellationToken.None);

        Assert.Equal(AppSettings.Defaults, state.Settings);
        Assert.Empty(state.Nodes);
    }

    [Fact]
    public async Task SaveAsyncThenLoadAsync_RoundTripsState()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "state.json");
        var store = new JsonStateStore(path);
        var state = AppState.Empty with
        {
            Settings = AppSettings.Defaults with
            {
                SystemProxyMode = SystemProxyMode.DoNotChange,
                Routing = new RoutingOptions(RouteMode.Global, ["example.internal"]),
                HealthCheck = AppSettings.Defaults.HealthCheck with
                {
                    Interval = TimeSpan.FromMinutes(2),
                    Method = HealthCheckMethod.Tcp,
                    Targets = [new Uri("https://status.example.com/health")]
                },
                NotificationsEnabled = false
            },
            Subscriptions =
            [
                new Subscription(
                    "sub-1",
                    "Example subscription",
                    new Uri("https://example.com/subscription"),
                    new DateTimeOffset(2026, 7, 17, 12, 30, 0, TimeSpan.Zero),
                    "Updated",
                    1)
            ],
            Nodes =
            [
                new ProxyNode("id-1", "US", ProxyProtocol.Vless, "example.com", 443, "sub-1", "vless://user@example.com:443#US")
            ],
            ActiveNodeId = "id-1"
        };

        await store.SaveAsync(state, CancellationToken.None);
        var loaded = await store.LoadAsync(CancellationToken.None);

        Assert.Equal("id-1", loaded.ActiveNodeId);
        Assert.Single(loaded.Nodes);
        Assert.Equal("example.com", loaded.Nodes[0].Host);
        Assert.Equal(SystemProxyMode.DoNotChange, loaded.Settings.SystemProxyMode);
        Assert.Equal(RouteMode.Global, loaded.Settings.Routing.Mode);
        Assert.Equal(["example.internal"], loaded.Settings.Routing.UserBlacklistRules);
        Assert.Equal(TimeSpan.FromMinutes(2), loaded.Settings.HealthCheck.Interval);
        Assert.Equal(HealthCheckMethod.Tcp, loaded.Settings.HealthCheck.Method);
        Assert.Equal(new Uri("https://status.example.com/health"), loaded.Settings.HealthCheck.Targets[0]);
        Assert.False(loaded.Settings.NotificationsEnabled);
        Assert.Single(loaded.Subscriptions);
        Assert.Equal("sub-1", loaded.Subscriptions[0].Id);
        Assert.Equal(new Uri("https://example.com/subscription"), loaded.Subscriptions[0].Url);
        Assert.Equal("Updated", loaded.Subscriptions[0].StatusMessage);
    }
}
