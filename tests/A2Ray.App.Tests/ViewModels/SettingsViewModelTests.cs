using A2Ray.App.ViewModels;
using A2Ray.Core.Geo;
using A2Ray.Core.Persistence;
using A2Ray.Core.Routing;
using Xunit;

namespace A2Ray.App.Tests.ViewModels;

public sealed class SettingsViewModelTests
{
    [Fact]
    public void LoadFrom_MapsOperationalSettingsToEditableValues()
    {
        var settings = AppSettings.Defaults with
        {
            StartWithWindows = true,
            UpdateSubscriptionsOnStart = true,
            SystemProxyMode = SystemProxyMode.Clear,
            Routing = AppSettings.Defaults.Routing with { Mode = RouteMode.Global },
            HealthCheck = AppSettings.Defaults.HealthCheck with
            {
                Enabled = false,
                Interval = TimeSpan.FromSeconds(45)
            },
            LocationRestrictionEnabled = true,
            AllowedLocations =
            [
                new GeoLocation("US", "California", "Los Angeles"),
                new GeoLocation("JP", null, null)
            ]
        };
        var viewModel = new SettingsViewModel();

        viewModel.LoadFrom(settings);

        Assert.True(viewModel.StartWithWindows);
        Assert.True(viewModel.UpdateSubscriptionsOnStart);
        Assert.Equal(SystemProxyMode.Clear, viewModel.SystemProxyMode);
        Assert.Equal(RouteMode.Global, viewModel.RouteMode);
        Assert.False(viewModel.HealthCheckEnabled);
        Assert.Equal(45, viewModel.HealthIntervalSeconds);
        Assert.True(viewModel.LocationRestrictionEnabled);
        Assert.Equal($"US, California, Los Angeles{Environment.NewLine}JP", viewModel.AllowedLocationsText);
        Assert.Equal(
            $"geosite:google{Environment.NewLine}geosite:github{Environment.NewLine}geosite:telegram",
            viewModel.BlacklistRulesText);
    }

    [Fact]
    public void ApplyTo_MapsEditableValuesAndPreservesUnexposedSettings()
    {
        var original = AppSettings.Defaults with
        {
            MinimizeToTrayOnStart = false,
            NotificationsEnabled = false,
            Routing = AppSettings.Defaults.Routing with { UserBlacklistRules = ["example.com"] },
            HealthCheck = AppSettings.Defaults.HealthCheck with { AutoSwitchEnabled = false }
        };
        var viewModel = new SettingsViewModel
        {
            StartWithWindows = true,
            UpdateSubscriptionsOnStart = true,
            SystemProxyMode = SystemProxyMode.DoNotChange,
            RouteMode = RouteMode.Global,
            HealthCheckEnabled = false,
            HealthIntervalSeconds = 90,
            LocationRestrictionEnabled = true,
            AllowedLocationsText = $"US, California, Los Angeles{Environment.NewLine}  JP  {Environment.NewLine}",
            BlacklistRulesText = $"example.com{Environment.NewLine}*.blocked.example"
        };

        var result = viewModel.ApplyTo(original);

        Assert.True(result.StartWithWindows);
        Assert.True(result.UpdateSubscriptionsOnStart);
        Assert.Equal(SystemProxyMode.DoNotChange, result.SystemProxyMode);
        Assert.Equal(RouteMode.Global, result.Routing.Mode);
        Assert.False(result.HealthCheck.Enabled);
        Assert.Equal(TimeSpan.FromSeconds(90), result.HealthCheck.Interval);
        Assert.True(result.LocationRestrictionEnabled);
        Assert.Equal(
        [
            new GeoLocation("US", "California", "Los Angeles"),
            new GeoLocation("JP", null, null)
        ],
        result.AllowedLocations);
        Assert.False(result.MinimizeToTrayOnStart);
        Assert.False(result.NotificationsEnabled);
        Assert.Equal(["example.com", "*.blocked.example"], result.Routing.UserBlacklistRules);
        Assert.False(result.HealthCheck.AutoSwitchEnabled);
    }
}
