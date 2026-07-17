namespace A2Ray.Core.Geo;

public static class LocationPolicy
{
    public static bool IsAllowed(
        GeoLocation? nodeLocation,
        bool restrictionEnabled,
        IReadOnlyList<GeoLocation> allowedLocations)
    {
        if (!restrictionEnabled)
        {
            return true;
        }

        if (nodeLocation is null || allowedLocations.Count == 0)
        {
            return false;
        }

        return allowedLocations.Any(rule => Matches(nodeLocation, rule));
    }

    private static bool Matches(GeoLocation node, GeoLocation rule)
    {
        return Equal(node.Country, rule.Country)
            && EmptyOrEqual(rule.Region, node.Region)
            && EmptyOrEqual(rule.City, node.City);
    }

    private static bool EmptyOrEqual(string? expected, string? actual)
    {
        return string.IsNullOrWhiteSpace(expected) || Equal(actual, expected);
    }

    private static bool Equal(string? left, string? right)
    {
        return string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
