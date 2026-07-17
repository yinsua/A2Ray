using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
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
    }
}
