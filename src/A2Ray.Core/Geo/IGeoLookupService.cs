namespace A2Ray.Core.Geo;

public interface IGeoLookupService
{
    Task<GeoLocation?> LookupAsync(string ipAddress, CancellationToken cancellationToken);
}
