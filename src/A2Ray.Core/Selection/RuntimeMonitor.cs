using A2Ray.Core.Health;
using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;

namespace A2Ray.Core.Selection;

public sealed record RuntimeMonitorResult(
    bool HealthAvailable,
    bool SwitchedNode,
    bool ShouldUpdateSubscriptions,
    string? ActiveNodeId,
    string Message,
    IReadOnlyList<ProxyNode> Nodes);

public sealed class RuntimeMonitor
{
    private readonly HealthCheckService _healthCheckService;
    private readonly FailoverCoordinator _failoverCoordinator;
    private readonly IProxyCoreRunner _proxyCoreRunner;

    public RuntimeMonitor(
        HealthCheckService healthCheckService,
        FailoverCoordinator failoverCoordinator,
        IProxyCoreRunner proxyCoreRunner)
    {
        _healthCheckService = healthCheckService;
        _failoverCoordinator = failoverCoordinator;
        _proxyCoreRunner = proxyCoreRunner;
    }

    public async Task<RuntimeMonitorResult> RunOnceAsync(AppState state, CancellationToken cancellationToken)
    {
        var health = await _healthCheckService.CheckAsync(state.Settings.HealthCheck, cancellationToken)
            .ConfigureAwait(false);
        if (health.Available)
        {
            return new RuntimeMonitorResult(true, false, false, state.ActiveNodeId, health.Message, state.Nodes);
        }


        return await RecoverAsync(state, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RuntimeMonitorResult> RecoverAsync(AppState state, CancellationToken cancellationToken)
    {

        var nodes = state.Nodes.ToArray();
        MarkStatus(nodes, state.ActiveNodeId, NodeStatus.Unavailable);
        var currentNodeId = state.ActiveNodeId;

        while (true)
        {
            var decision = _failoverCoordinator.DecideNext(nodes, currentNodeId, state.Settings);
            if (decision.Candidate is null)
            {
                return new RuntimeMonitorResult(
                    false,
                    false,
                    decision.ShouldUpdateSubscriptions,
                    state.ActiveNodeId,
                    decision.Message,
                    nodes);
            }

            try
            {
                await _proxyCoreRunner.StartAsync(decision.Candidate, state.Settings, cancellationToken)
                    .ConfigureAwait(false);
                MarkStatus(nodes, decision.Candidate.Id, NodeStatus.Available);
                return new RuntimeMonitorResult(
                    false,
                    true,
                    false,
                    decision.Candidate.Id,
                    decision.Message,
                    nodes);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                MarkStatus(nodes, decision.Candidate.Id, NodeStatus.Unavailable);
                currentNodeId = decision.Candidate.Id;
            }
        }
    }

    private static void MarkStatus(ProxyNode[] nodes, string? nodeId, NodeStatus status)
    {
        var index = Array.FindIndex(nodes, node => node.Id == nodeId);
        if (index >= 0)
        {
            nodes[index] = nodes[index] with { Status = status };
        }
    }
}
