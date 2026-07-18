using A2Ray.Core.Persistence;
using A2Ray.Core.Routing;

namespace A2Ray.App.ViewModels;

public sealed class SettingsViewModel
{
    public bool StartWithWindows { get; set; }

    public bool UpdateSubscriptionsOnStart { get; set; }

    public SystemProxyMode SystemProxyMode { get; set; }

    public RouteMode RouteMode { get; set; }

    public bool HealthCheckEnabled { get; set; }

    public int HealthIntervalSeconds { get; set; }

    public bool LocationRestrictionEnabled { get; set; }

    public string AllowedLocationsText { get; set; } = "";
}
