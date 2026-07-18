using A2Ray.Core.Health;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;
using A2Ray.Core.Selection;
using Xunit;

namespace A2Ray.Core.Tests.Selection;

public sealed class RuntimeMonitorTests
{
    [Fact]
    public async Task RunOnceAsync_SwitchesNodeWhenHealthFails()
    {
        var node1 = new ProxyNode("1", "Bad", ProxyProtocol.Vless, "bad.example", 443, "sub", "vless://bad");
        var node2 = new ProxyNode("2", "Good", ProxyProtocol.Vless, "good.example", 443, "sub", "vless://good");
        var state = AppState.Empty with { Nodes = [node1, node2], ActiveNodeId = "1" };
        var runner = new FakeRunner();
        var monitor = new RuntimeMonitor(
            new HealthCheckService(new FakeProbe(false)),
            new FailoverCoordinator(),
            runner);

        var result = await monitor.RunOnceAsync(state, CancellationToken.None);

        Assert.True(result.SwitchedNode);
        Assert.Equal("2", result.ActiveNodeId);
        Assert.Equal("2", runner.StartedNodeId);
    }

    private sealed class FakeProbe : IHealthProbe
    {
        private readonly bool _available;

        public FakeProbe(bool available)
        {
            _available = available;
        }

        public Task<HealthCheckResult> CheckAsync(Uri target, TimeSpan timeout, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HealthCheckResult(_available, target, _available ? "OK" : "Failed"));
        }
    }

    private sealed class FakeRunner : IProxyCoreRunner
    {
        public string? StartedNodeId { get; private set; }

        public Task StartAsync(ProxyNode node, AppSettings settings, CancellationToken cancellationToken)
        {
            StartedNodeId = node.Id;
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
