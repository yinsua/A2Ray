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
        Assert.Equal(NodeStatus.Unavailable, result.Nodes.Single(node => node.Id == "1").Status);
    }

    [Fact]
    public async Task RunOnceAsync_StopsWhenAutoSwitchIsDisabled()
    {
        var node1 = new ProxyNode("1", "Bad", ProxyProtocol.Vless, "bad.example", 443, "sub", "vless://bad");
        var node2 = new ProxyNode("2", "Good", ProxyProtocol.Vless, "good.example", 443, "sub", "vless://good");
        var state = AppState.Empty with
        {
            Nodes = [node1, node2],
            ActiveNodeId = "1",
            Settings = AppSettings.Defaults with
            {
                HealthCheck = AppSettings.Defaults.HealthCheck with { AutoSwitchEnabled = false }
            }
        };
        var runner = new FakeRunner();
        var monitor = new RuntimeMonitor(
            new HealthCheckService(new FakeProbe(false)),
            new FailoverCoordinator(),
            runner);

        var result = await monitor.RunOnceAsync(state, CancellationToken.None);

        Assert.False(result.SwitchedNode);
        Assert.False(result.ShouldUpdateSubscriptions);
        Assert.Null(runner.StartedNodeId);
    }

    [Fact]
    public async Task RunOnceAsync_ExhaustsStartFailuresAndMarksNodesUnavailable()
    {
        var nodes = new[]
        {
            new ProxyNode("1", "Current", ProxyProtocol.Vless, "one.example", 443, "sub", "vless://one"),
            new ProxyNode("2", "Broken", ProxyProtocol.Vless, "two.example", 443, "sub", "vless://two"),
            new ProxyNode("3", "Good", ProxyProtocol.Vless, "three.example", 443, "sub", "vless://three")
        };
        var runner = new FailingNodeRunner("2");
        var monitor = new RuntimeMonitor(
            new HealthCheckService(new FakeProbe(false)),
            new FailoverCoordinator(),
            runner);

        var result = await monitor.RunOnceAsync(
            AppState.Empty with { Nodes = nodes, ActiveNodeId = "1" },
            CancellationToken.None);

        Assert.True(result.SwitchedNode);
        Assert.Equal("3", result.ActiveNodeId);
        Assert.Equal(["2", "3"], runner.Attempts);
        Assert.Equal(NodeStatus.Unavailable, result.Nodes.Single(node => node.Id == "1").Status);
        Assert.Equal(NodeStatus.Unavailable, result.Nodes.Single(node => node.Id == "2").Status);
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

    private sealed class FailingNodeRunner : IProxyCoreRunner
    {
        private readonly string _failedNodeId;

        public FailingNodeRunner(string failedNodeId)
        {
            _failedNodeId = failedNodeId;
        }

        public List<string> Attempts { get; } = [];

        public Task StartAsync(ProxyNode node, AppSettings settings, CancellationToken cancellationToken)
        {
            Attempts.Add(node.Id);
            return node.Id == _failedNodeId
                ? Task.FromException(new InvalidOperationException("start failed"))
                : Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
