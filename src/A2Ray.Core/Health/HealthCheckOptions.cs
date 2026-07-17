namespace A2Ray.Core.Health;

public enum HealthCheckMethod
{
    Http,
    Tcp,
    Ping
}

public sealed record HealthCheckOptions(
    bool Enabled,
    TimeSpan Interval,
    HealthCheckMethod Method,
    IReadOnlyList<Uri> Targets,
    bool AutoSwitchEnabled,
    bool AutoUpdateSubscriptionsEnabled);
