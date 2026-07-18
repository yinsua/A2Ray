namespace A2Ray.Core.Geo;

public sealed class GeoLocationCache
{
    private readonly IGeoLookupService _lookupService;
    private readonly Dictionary<string, GeoLocation> _cache = new(StringComparer.OrdinalIgnoreCase);

    public GeoLocationCache(IGeoLookupService lookupService)
    {
        _lookupService = lookupService;
    }

    public async Task<GeoLocation?> GetOrLookupAsync(string ipAddress, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(ipAddress, out var cached))
        {
            return cached;
        }

        var location = await _lookupService.LookupAsync(ipAddress, cancellationToken).ConfigureAwait(false);
        if (location is not null)
        {
            _cache[ipAddress] = location;
        }

        return location;
    }
}
