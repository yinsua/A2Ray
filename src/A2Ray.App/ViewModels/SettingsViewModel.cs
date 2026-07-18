using A2Ray.Core.Geo;
using A2Ray.Core.Persistence;
using A2Ray.Core.Routing;

namespace A2Ray.App.ViewModels;

public sealed class SettingsViewModel
{
    public bool StartWithWindows { get; set; }

    public bool UpdateSubscriptionsOnStart { get; set; }

    public SystemProxyMode SystemProxyMode { get; set; }

    public RouteMode RouteMode { get; set; }

    public string BlacklistRulesText { get; set; } = "";

    public bool HealthCheckEnabled { get; set; }

    public int HealthIntervalSeconds { get; set; }

    public bool LocationRestrictionEnabled { get; set; }

    public string AllowedLocationsText { get; set; } = "";

    public void LoadFrom(AppSettings settings)
    {
        StartWithWindows = settings.StartWithWindows;
        UpdateSubscriptionsOnStart = settings.UpdateSubscriptionsOnStart;
        SystemProxyMode = settings.SystemProxyMode;
        RouteMode = settings.Routing.Mode;
        BlacklistRulesText = string.Join(Environment.NewLine, settings.Routing.UserBlacklistRules);
        HealthCheckEnabled = settings.HealthCheck.Enabled;
        HealthIntervalSeconds = Math.Max(1, (int)settings.HealthCheck.Interval.TotalSeconds);
        LocationRestrictionEnabled = settings.LocationRestrictionEnabled;
        AllowedLocationsText = string.Join(
            Environment.NewLine,
            settings.AllowedLocations.Select(FormatLocation));
    }

    public AppSettings ApplyTo(AppSettings settings)
    {
        return settings with
        {
            StartWithWindows = StartWithWindows,
            UpdateSubscriptionsOnStart = UpdateSubscriptionsOnStart,
            SystemProxyMode = SystemProxyMode,
            Routing = settings.Routing with
            {
                Mode = RouteMode,
                UserBlacklistRules = ParseLines(BlacklistRulesText)
            },
            HealthCheck = settings.HealthCheck with
            {
                Enabled = HealthCheckEnabled,
                Interval = TimeSpan.FromSeconds(Math.Max(1, HealthIntervalSeconds))
            },
            LocationRestrictionEnabled = LocationRestrictionEnabled,
            AllowedLocations = ParseLocations(AllowedLocationsText)
        };
    }

    private static string FormatLocation(GeoLocation location)
    {
        return string.Join(", ", new[] { location.Country, location.Region, location.City }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    private static IReadOnlyList<GeoLocation> ParseLocations(string value)
    {
        return value.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(',', 3, StringSplitOptions.TrimEntries))
            .Where(parts => parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0]))
            .Select(parts => new GeoLocation(
                parts[0],
                parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1] : null,
                parts.Length > 2 && !string.IsNullOrWhiteSpace(parts[2]) ? parts[2] : null))
            .ToArray();
    }

    private static IReadOnlyList<string> ParseLines(string value)
    {
        return value.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
