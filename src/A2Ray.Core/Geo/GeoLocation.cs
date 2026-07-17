namespace A2Ray.Core.Geo;

public sealed record GeoLocation(
    string Country,
    string? Region,
    string? City,
    string? Asn = null);
