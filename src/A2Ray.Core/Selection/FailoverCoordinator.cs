using A2Ray.Core.Nodes;
using A2Ray.Core.Persistence;

namespace A2Ray.Core.Selection;

public sealed record FailoverDecision(
    ProxyNode? Candidate,
    bool ShouldUpdateSubscriptions,
    string Message);

public sealed class FailoverCoordinator
{
    public FailoverDecision DecideNext(
        IReadOnlyList<ProxyNode> nodes,
        string? currentNodeId,
        AppSettings settings)
    {
        if (!settings.HealthCheck.AutoSwitchEnabled)
        {
            return new FailoverDecision(null, false, "Automatic switching is disabled.");
        }

        var candidate = NodeSelector.NextCandidate(nodes, currentNodeId, settings);
        return candidate is null
            ? new FailoverDecision(null, settings.HealthCheck.AutoUpdateSubscriptionsEnabled, "No local candidate is available.")
            : new FailoverDecision(candidate, false, $"Switch to {candidate.Name}.");
    }
}
