using A2Ray.Core.Health;
using A2Ray.Core.Persistence;
using A2Ray.Core.ProxyCore;

namespace A2Ray.Core.Selection;

public sealed record RuntimeMonitorResult(
    bool HealthAvailable,
    bool SwitchedNode,
    bool ShouldUpdateSubscriptions,
    string? ActiveNodeId,
    string Message);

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
            return new RuntimeMonitorResult(true, false, false, state.ActiveNodeId, health.Message);
        }

        var decision = _failoverCoordinator.DecideNext(state.Nodes, state.ActiveNodeId, state.Settings);
        if (decision.Candidate is null)
        {
            return new RuntimeMonitorResult(false, false, decision.ShouldUpdateSubscriptions, state.ActiveNodeId, decision.Message);
        }

        await _proxyCoreRunner.StartAsync(decision.Candidate, state.Settings, cancellationToken)
            .ConfigureAwait(false);
        return new RuntimeMonitorResult(false, true, false, decision.Candidate.Id, decision.Message);
    }
}
