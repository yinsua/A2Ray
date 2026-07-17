namespace A2Ray.Core.Health;

public sealed class HealthCheckService
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);
    private readonly IHealthProbe _probe;

    public HealthCheckService(IHealthProbe probe)
    {
        _probe = probe;
    }

    public async Task<HealthCheckResult> CheckAsync(
        HealthCheckOptions options,
        CancellationToken cancellationToken)
    {
        if (!options.Enabled)
        {
            return new HealthCheckResult(true, null, "Health check disabled.");
        }

        foreach (var target in options.Targets)
        {
            var result = await _probe.CheckAsync(target, DefaultTimeout, cancellationToken);
            if (result.Available)
            {
                return result;
            }
        }

        return new HealthCheckResult(false, null, "All health check targets failed.");
    }
}
