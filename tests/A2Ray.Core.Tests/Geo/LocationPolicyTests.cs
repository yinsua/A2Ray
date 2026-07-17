using A2Ray.Core.Geo;
using Xunit;

namespace A2Ray.Core.Tests.Geo;

public sealed class LocationPolicyTests
{
    [Fact]
    public void IsAllowed_ReturnsTrueWhenRestrictionDisabled()
    {
        var allowed = LocationPolicy.IsAllowed(null, restrictionEnabled: false, Array.Empty<GeoLocation>());

        Assert.True(allowed);
    }

    [Fact]
    public void IsAllowed_ReturnsFalseForUnknownLocationWhenRestrictionEnabled()
    {
        var allowed = LocationPolicy.IsAllowed(null, restrictionEnabled: true, [new GeoLocation("美国", null, null)]);

        Assert.False(allowed);
    }

    [Fact]
    public void IsAllowed_MatchesCountryLevelRule()
    {
        var allowed = LocationPolicy.IsAllowed(
            new GeoLocation("美国", "加州", "洛杉矶"),
            restrictionEnabled: true,
            [new GeoLocation("美国", null, null)]);

        Assert.True(allowed);
    }

    [Fact]
    public void IsAllowed_MatchesRegionLevelRule()
    {
        var allowed = LocationPolicy.IsAllowed(
            new GeoLocation("美国", "加州", "洛杉矶"),
            restrictionEnabled: true,
            [new GeoLocation("美国", "加州", null)]);

        Assert.True(allowed);
    }

    [Fact]
    public void IsAllowed_RejectsDifferentRegion()
    {
        var allowed = LocationPolicy.IsAllowed(
            new GeoLocation("美国", "纽约州", "纽约"),
            restrictionEnabled: true,
            [new GeoLocation("美国", "加州", null)]);

        Assert.False(allowed);
    }
}
