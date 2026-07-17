namespace A2Ray.Core.Health;

public sealed record HealthCheckResult(bool Available, Uri? Target, string Message);
