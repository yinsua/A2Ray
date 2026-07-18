using A2Ray.Core.Geo;
using A2Ray.Core.Health;
using A2Ray.Core.Routing;

namespace A2Ray.Core.Persistence;

public enum SystemProxyMode
{
    Clear,
    AutoConfigure,
    DoNotChange
}

public sealed record AppSettings(
    bool StartWithWindows,
    bool MinimizeToTrayOnStart,
    bool UpdateSubscriptionsOnStart,
    bool ContinueWithCachedNodesWhenStartupUpdateFails,
    SystemProxyMode SystemProxyMode,
    RoutingOptions Routing,
    HealthCheckOptions HealthCheck,
    bool LocationRestrictionEnabled,
    IReadOnlyList<GeoLocation> AllowedLocations,
    bool NotificationsEnabled)
{
    public static AppSettings Defaults { get; } = new(
        StartWithWindows: false,
        MinimizeToTrayOnStart: true,
        UpdateSubscriptionsOnStart: false,
        ContinueWithCachedNodesWhenStartupUpdateFails: true,
        SystemProxyMode: SystemProxyMode.AutoConfigure,
        Routing: new RoutingOptions(
            RouteMode.BypassMainland,
            ["geosite:google", "geosite:github", "geosite:telegram"]),
        HealthCheck: new HealthCheckOptions(
            Enabled: true,
            Interval: TimeSpan.FromSeconds(30),
            Method: HealthCheckMethod.Http,
            Targets:
            [
                new Uri("https://www.google.com/generate_204"),
                new Uri("https://www.cloudflare.com/cdn-cgi/trace")
            ],
            AutoSwitchEnabled: true,
            AutoUpdateSubscriptionsEnabled: true),
        LocationRestrictionEnabled: false,
        AllowedLocations: Array.Empty<GeoLocation>(),
        NotificationsEnabled: true);
}
