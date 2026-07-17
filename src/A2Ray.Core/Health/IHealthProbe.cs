namespace A2Ray.Core.Health;

public interface IHealthProbe
{
    Task<HealthCheckResult> CheckAsync(Uri target, TimeSpan timeout, CancellationToken cancellationToken);
}
